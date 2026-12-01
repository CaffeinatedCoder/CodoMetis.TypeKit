using System.Linq.Expressions;
using System.Reflection;
using CodoMetis.TypeKit.EntityFrameworkCore.Tests.Variants;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace CodoMetis.TypeKit.EntityFrameworkCore.Tests;

/// <summary>What a <c>Contains</c> over a primitive collection reads.</summary>
public enum ContainsShape
{
    /// <summary><c>ids.Contains(r.P)</c>, a captured list of two values.</summary>
    CapturedList,

    /// <summary><c>ids.Contains(r.N)</c>, a captured list of a value and a null, over a nullable column.</summary>
    CapturedListWithNull,

    /// <summary><c>r.Tags.Contains(x)</c>, a column's primitive collection, whose elements are never null.</summary>
    Element,

    /// <summary><c>r.NTags.Contains(x)</c>, a primitive collection that holds nulls, searched for a value.</summary>
    NullableElement,

    /// <summary><c>r.NTags.Contains(null)</c>, the same searched for a null.</summary>
    NullElement,

    /// <summary><c>r.NTags.Where(e =&gt; e == x).Any()</c>, what a refusal of <see cref="NullableElement"/> asks the application to write.</summary>
    NullableElementAny,

    /// <summary><c>r.NTags.Where(e =&gt; e == null).Any()</c>, the same for <see cref="NullElement"/>.</summary>
    NullElementAny,

    /// <summary><see cref="Element"/> as the model's query filter, which EF adds after the query's own tree is seen.</summary>
    FilterElement,

    /// <summary><see cref="NullElement"/> as the model's query filter.</summary>
    FilterNullElement,
}

/// <summary>
/// A value object in <c>Contains</c> over a primitive collection on SQL Server 2025 at compatibility level 170, where
/// EF Core 11 stores the collection as <c>json</c> and writes <c>JSON_CONTAINS</c> (issue 316): for every wrapped kind
/// of <see cref="WrappedKinds"/>, the rows the query over the value object answers are those of the same query over the
/// wrapped type, with the same SQL, and those LINQ to Objects answers, or a difference that is EF's own over the wrapped
/// type, pinned in design/knowledge (<see cref="Known"/>).
/// </summary>
/// <remarks>
/// Run beside the 2022 container on CI's Linux leg, in a container of its own (<see cref="SqlServer2025"/>).
/// </remarks>
[Collection(SqlServer2025Collection.Name)]
[Trait("Needs", "Docker")]
public sealed class SqlServer2025ContainsTests(SqlServer2025 server)
{
    /// <summary>Every kind a key or a query wraps, each once.</summary>
    public static IEnumerable<WrappedKind> Kinds => WrappedKinds.Keys.Concat(WrappedKinds.Queries).Distinct();

    public static TheoryData<string, ContainsShape> Cases()
    {
        var cases = new TheoryData<string, ContainsShape>();
        foreach (var kind in Kinds)
            foreach (var shape in Enum.GetValues<ContainsShape>())
                cases.Add(kind.Name, shape);
        return cases;
    }

    private const int Level = 170;

    [Theory]
    [MemberData(nameof(Cases))]
    public async Task At_level_170_Contains_over_a_value_object_answers_as_memory_or_is_refused_naming_it(string kind, ContainsShape shape)
    {
        var wrappedKind = WrappedKinds.Named(kind);
        var database = await server.DatabaseAsync("typekit_contains");

        var plain = Run(wrappedKind, shape, valueObject: false, database);
        var valueObject = Run(wrappedKind, shape, valueObject: true, database);
        var memory = Memory(wrappedKind, shape);

        // SQL Server's time holds less than a day: the rows are refused when they are written, as the wrapped type's (KB-051).
        if (plain.Refusal is DbUpdateException && wrappedKind.Wrapped == typeof(TimeSpan))
        {
            // A filter the model refuses is refused before a row is written.
            if (RefusedOnJson(wrappedKind, shape) && shape == ContainsShape.FilterNullElement) valueObject.Refusal.ShouldBeOfType<InvalidOperationException>();
            else valueObject.Refusal.ShouldBeOfType<DbUpdateException>();
            return;
        }

        if (RefusedOnJson(wrappedKind, shape))
        {
            valueObject.Refusal.ShouldBeOfType<InvalidOperationException>().Message
                       .ShouldStartWith($"Contains over 'ContainsRow<{wrappedKind.ValueObject.Name}, {wrappedKind.ValueObject.Name}?>.NTags', a collection of {wrappedKind.ValueObject.Name}? stored as json, is not translated");
        }
        else
        {
            valueObject.Refusal.ShouldBeNull();
            valueObject.Rows.ShouldBe(memory, $"the rows memory answers, where SQL Server 2025 answers{Environment.NewLine}{valueObject.Sql}");
        }

        // Where TypeKit rewrites nothing, the SQL is the wrapped type's.
        if (!Rewritten(wrappedKind, shape) && plain.Refusal is null) valueObject.Sql.ShouldBe(plain.Sql, "the SQL of the same query over the wrapped type");

        if (plain.Refusal is null && plain.Rows!.SequenceEqual(memory)) return;
        Known(wrappedKind, shape, plain).ShouldNotBeNull($"over the wrapped type SQL Server 2025 answers {Shown(plain)} where memory answers [{string.Join(", ", memory)}]:{Environment.NewLine}{plain.Sql}");
    }

    /// <summary>On EF Core 11, <c>Contains</c> over a json collection of a value object is rewritten to <c>Any</c>.</summary>
    private static bool Rewritten(WrappedKind kind, ContainsShape shape) =>
#if NET11_0_OR_GREATER
        shape is ContainsShape.Element or ContainsShape.NullableElement or ContainsShape.NullElement or ContainsShape.FilterElement or ContainsShape.FilterNullElement;
#else
        false;
#endif

    /// <summary>On EF Core 11, <c>Contains</c> over a json collection of a nullable struct value object is refused (JsonCollectionContains).</summary>
    private static bool RefusedOnJson(WrappedKind kind, ContainsShape shape) =>
        Rewritten(kind, shape) && kind.ValueObject.IsValueType && shape is ContainsShape.NullableElement or ContainsShape.NullElement or ContainsShape.FilterNullElement;

    /// <summary>
    /// A guard against a vacuous run: at level 170 the column is <c>json</c>, EF Core 11 writes <c>JSON_CONTAINS</c> over
    /// the wrapped type, and over the value object the query reads the collection with <c>OPENJSON</c>.
    /// </summary>
    [Fact]
    public async Task The_catalogue_reaches_JSON_CONTAINS()
    {
        var database = await server.DatabaseAsync("typekit_contains");

        var sql = Run(WrappedKinds.Int32, ContainsShape.Element, valueObject: false, database).Sql ?? throw new ShouldAssertException("refused");

#if NET11_0_OR_GREATER
        sql.ShouldContain("JSON_CONTAINS([c].[Tags], @x) = 1");
#else
        sql.ShouldContain("OPENJSON([c].[Tags])");
#endif
        (Run(WrappedKinds.Int32, ContainsShape.Element, valueObject: true, database).Sql ?? throw new ShouldAssertException("refused")).ShouldContain("OPENJSON([c].[Tags])");
    }

    private const string JsonContainsRefusesTheType = "KB-086: SQL Server 2025 refuses JSON_CONTAINS of a date, a time, a datetime2, a datetimeoffset, a float or a uniqueidentifier, which EF Core 11 writes for Contains over a json collection, and finds no date or time written as a literal";

    private const string JsonContainsFindsNoNull = "KB-087: EF Core 11 translates Contains(null) over a json collection to a JSON_CONTAINS that answers no row, where memory answers the rows that hold a null";

    /// <summary>
    /// The differences from memory over the wrapped type that are EF Core 11's own at level 170, each pinned in
    /// design/knowledge with a test of plain EF Core (<c>test/CodoMetis.TypeKit.Facts</c>); null for any other.
    /// </summary>
    private static string? Known(WrappedKind kind, ContainsShape shape, Answer plain)
    {
        if (!Rewritten(kind, shape)) return null;
        if (plain.Refusal?.Message.Contains("of json_contains function", StringComparison.Ordinal) == true
         && Array.IndexOf([typeof(DateTime), typeof(DateTimeOffset), typeof(DateOnly), typeof(TimeOnly), typeof(Guid), typeof(double)], kind.Wrapped) >= 0)
            return JsonContainsRefusesTheType;
        // A query filter's item is a literal: text, which a date's JSON does not hold as written.
        if (shape == ContainsShape.FilterElement && plain.Rows is [] && plain.Sql?.Contains("JSON_CONTAINS([c].[Tags], '", StringComparison.Ordinal) == true
         && Array.IndexOf([typeof(DateTime), typeof(DateTimeOffset), typeof(TimeOnly)], kind.Wrapped) >= 0)
            return JsonContainsRefusesTheType;
        if (shape is ContainsShape.NullElement or ContainsShape.FilterNullElement && plain.Rows is [] && plain.Sql?.Contains("JSON_CONTAINS", StringComparison.Ordinal) == true) return JsonContainsFindsNoNull;
        return null;
    }

    internal sealed record Answer(string[]? Rows, string? Sql, Exception? Refusal);

    private static string Shown(Answer answer) => answer.Refusal is { } refusal ? $"{refusal.GetType().Name}: {refusal.Message}" : $"[{string.Join(", ", answer.Rows!)}]";

    private static Answer Run(WrappedKind kind, ContainsShape shape, bool valueObject, string database) =>
        (Answer)Typed(nameof(RunTyped), kind, valueObject).Invoke(null, [kind, shape, valueObject, database])!;

    private static string[] Memory(WrappedKind kind, ContainsShape shape) =>
        (string[])Typed(nameof(MemoryTyped), kind, valueObject: false).Invoke(null, [kind, shape])!;

    /// <summary><paramref name="name"/> closed over the element type and its optional form, <c>int</c> and <c>int?</c>, or a class twice.</summary>
    private static MethodInfo Typed(string name, WrappedKind kind, bool valueObject)
    {
        var element = valueObject ? kind.ValueObject : kind.Wrapped;
        var optional = element.IsValueType ? typeof(Nullable<>).MakeGenericType(element) : element;
        return typeof(SqlServer2025ContainsTests).GetMethod(name, BindingFlags.NonPublic | BindingFlags.Static)!.MakeGenericMethod(element, optional);
    }

    private static int _schemas;

    private static Answer RunTyped<T, TN>(WrappedKind kind, ContainsShape shape, bool valueObject, string database)
    {
        var filtered = shape is ContainsShape.FilterElement or ContainsShape.FilterNullElement;
        var model = new ContainsModel(typeof(ContainsRow<T, TN>), $"c{Interlocked.Increment(ref _schemas)}", filtered ? Predicate<T, TN>(kind, shape, valueObject) : null);
        try
        {
            using (var create = ContainsDb.Create(model, database, valueObject, Level))
            {
                create.GetService<Microsoft.EntityFrameworkCore.Storage.IRelationalDatabaseCreator>().CreateTables();
                create.AddRange(Rows<T, TN>(kind, valueObject));
                create.SaveChanges();
            }

            using var db = ContainsDb.Create(model, database, valueObject, Level);
            var rows = db.Set<ContainsRow<T, TN>>();
            var query = (filtered ? rows : rows.Where(Predicate<T, TN>(kind, shape, valueObject))).OrderBy(r => r.Id).Select(r => r.Id);
            var sql = query.ToQueryString().Replace($"[{model.Schema}].", "", StringComparison.Ordinal);
            return new Answer([.. query.ToList().Select(id => id.ToString(System.Globalization.CultureInfo.InvariantCulture))], sql, null);
        }
        catch (Exception exception) when (exception is not ShouldAssertException)
        {
            return new Answer(null, null, exception is TargetInvocationException { InnerException: { } inner } ? inner : exception);
        }
    }

    private static string[] MemoryTyped<T, TN>(WrappedKind kind, ContainsShape shape) =>
        [.. Rows<T, TN>(kind, valueObject: false).AsQueryable().Where(Predicate<T, TN>(kind, shape, valueObject: false)).OrderBy(r => r.Id)
                                                 .Select(r => r.Id.ToString(System.Globalization.CultureInfo.InvariantCulture))];

    /// <summary>
    /// Three rows: each value as <c>P</c>, the middle one without an <c>N</c>, and collections that hold each value,
    /// one with a null among values and one with nothing but a null.
    /// </summary>
    private static List<ContainsRow<T, TN>> Rows<T, TN>(WrappedKind kind, bool valueObject)
    {
        T Value(int index) => (T)Of(index);
        TN Optional(int? index) => index is { } i ? (TN)Of(i) : default!;
        object Of(int index)
        {
            var wrapped = kind.Values[index % kind.Values.Length];
            return valueObject ? kind.Wrap(wrapped) : wrapped;
        }

        return
        [
            new() { Id = 1, P = Value(0), N = Optional(1), Tags = [Value(0), Value(1)], NTags = [Optional(0), Optional(null)] },
            new() { Id = 2, P = Value(1), N = Optional(null), Tags = [Value(1)], NTags = [Optional(1)] },
            new() { Id = 3, P = Value(2), N = Optional(2), Tags = [Value(2), Value(0)], NTags = [Optional(null)] },
        ];
    }

    /// <summary>The case's condition, with what it looks for captured, as a closure captures it, so that EF reads a parameter.</summary>
    private static Expression<Func<ContainsRow<T, TN>, bool>> Predicate<T, TN>(WrappedKind kind, ContainsShape shape, bool valueObject)
    {
        object Of(int index)
        {
            var wrapped = kind.Values[index % kind.Values.Length];
            return valueObject ? kind.Wrap(wrapped) : wrapped;
        }

        var x = (T)Of(1);
        var optional = (TN)Of(1);
        var none = default(TN);
        List<T> ids = [(T)Of(0), (T)Of(2)];
        List<TN> withNull = [(TN)Of(1), default!];

        return shape switch
        {
            ContainsShape.CapturedList         => r => ids.Contains(r.P),
            ContainsShape.CapturedListWithNull => r => withNull.Contains(r.N),
            ContainsShape.Element or ContainsShape.FilterElement => r => r.Tags.Contains(x),
            ContainsShape.NullableElement      => r => r.NTags.Contains(optional),
            ContainsShape.NullElement or ContainsShape.FilterNullElement => r => r.NTags.Contains(none!),
            ContainsShape.NullableElementAny   => AnyEquals<T, TN>(optional),
            ContainsShape.NullElementAny       => AnyEquals<T, TN>(none),
            _                                  => throw new ArgumentOutOfRangeException(nameof(shape), shape, null),
        };
    }

    /// <summary><c>r =&gt; r.NTags.Where(e =&gt; e == value).Any()</c>, through the type's own <c>==</c>, which C# cannot write over a type parameter.</summary>
    private static Expression<Func<ContainsRow<T, TN>, bool>> AnyEquals<T, TN>(TN? value)
    {
        var row = Expression.Parameter(typeof(ContainsRow<T, TN>), "r");
        var element = Expression.Parameter(typeof(TN), "e");
        Expression<Func<TN?>> captured = () => value;
        var equals = Expression.Lambda<Func<TN, bool>>(Expression.Equal(element, captured.Body), element);
        var where = Expression.Call(typeof(Enumerable), nameof(Enumerable.Where), [typeof(TN)], Expression.Property(row, nameof(ContainsRow<T, TN>.NTags)), equals);
        var any = Expression.Call(typeof(Enumerable), nameof(Enumerable.Any), [typeof(TN)], where);
        return Expression.Lambda<Func<ContainsRow<T, TN>, bool>>(any, row);
    }
}

/// <summary>A row of the <c>Contains</c> run: a value, an optional one, and two primitive collections, the second of optional values.</summary>
public class ContainsRow<T, TN>
{
    public int Id { get; set; }

    public T P { get; set; } = default!;

    public TN N { get; set; } = default!;

    public List<T> Tags { get; set; } = [];

    public List<TN> NTags { get; set; } = [];
}

public sealed record ContainsModel(Type Row, string Schema, LambdaExpression? Filter = null);

public sealed class ContainsDb(DbContextOptions<ContainsDb> options, ContainsModel model) : DbContext(options)
{
    public ContainsModel Descriptor => model;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(model.Schema);
        var row = modelBuilder.Entity(model.Row).ToTable("ContainsRow");
        row.Property("Id").ValueGeneratedNever();
        row.Property("P").IsRequired();
        row.Property("N").IsRequired(false);
        row.PrimitiveCollection("Tags").IsRequired().ElementType().IsRequired();
        row.PrimitiveCollection("NTags").IsRequired().ElementType().IsRequired(false);
        if (model.Filter is { } filter) row.HasQueryFilter(filter);
    }

    public static ContainsDb Create(ContainsModel model, string connectionString, bool valueObject, int level)
    {
        var builder = TestOptions.For<ContainsDb>().UseSqlServer(connectionString, sql => sql.UseCompatibilityLevel(level))
                                 .ReplaceService<IModelCacheKeyFactory, ContainsModelCacheKey>();
        if (valueObject) builder = builder.UseTypeKit();
        return new ContainsDb(builder.Options, model);
    }
}

public sealed class ContainsModelCacheKey : IModelCacheKeyFactory
{
    public object Create(DbContext context, bool designTime) =>
        context is ContainsDb db ? (db.GetType(), db.Descriptor, designTime) : (context.GetType(), designTime);
}
