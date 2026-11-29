using CodoMetis.TypeKit.EntityFrameworkCore.Tests.Variants;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;

namespace CodoMetis.TypeKit.EntityFrameworkCore.Tests;

/// <summary>
/// A collection of value objects is stored as the same collection of what they wrap: a primitive collection,
/// however the application configures it, and the members of a complex or an owned collection in a JSON column.
/// </summary>
/// <remarks>
/// <para>
/// The oracle is a differential: each model is built twice, over the value object under <c>UseTypeKit()</c> and over
/// the wrapped type under plain EF, and the two agree on what the column is, on the text SQLite stores and on what is
/// read back. A model plain EF refuses for the wrapped type is no case.
/// </para>
/// <para>
/// EF Core 11 decides whether a member is a primitive collection when it is configured: <c>Property</c> no longer
/// makes one, <c>PrimitiveCollection</c> and the convention do (issue 215, KB-074). So the three ways of configuring
/// one are an axis, with every kind a query reads and both collection types. And EF Core 11 prefers a complex
/// collection to an owned one for a JSON column, so both are rows (decision 95's class: the collection × how it is
/// configured × the element's kind × the provider).
/// </para>
/// </remarks>
public sealed class CollectionVariantTests : IDisposable
{
    private readonly SqliteConnection _connection = new("Data Source=:memory:");

    public sealed class Tagged<T>
    {
        public int Id { get; set; }

        public List<T> Tags { get; set; } = [];

        public T[] More { get; set; } = [];
    }

    public sealed class Line<T>
    {
        public T Sku { get; set; } = default!;

        public int Count { get; set; }
    }

    public sealed class Basket<T>
    {
        public int Id { get; set; }

        public List<Line<T>> Lines { get; set; } = [];
    }

    public const string ByConvention = "by convention", ByPrimitiveCollection = "PrimitiveCollection", ByProperty = "Property";

    public const string ComplexJson = "a complex collection as JSON", OwnedJson = "an owned collection as JSON";

    private static readonly string[] Configurations = [ByConvention, ByPrimitiveCollection, ByProperty];

    public static TheoryData<string, string, string> PrimitiveCollections()
    {
        var data = new TheoryData<string, string, string>();
        foreach (var provider in KeyShapes.Providers)
        foreach (var configuration in Configurations)
        foreach (var kind in WrappedKinds.Queries)
            data.Add(provider, configuration, kind.Name);

        return data;
    }

    [Theory]
    [MemberData(nameof(PrimitiveCollections))]
    public void A_collection_of_value_objects_is_the_column_a_collection_of_the_wrapped_type_is(string provider, string configuration, string kind)
    {
        var wrapped = WrappedKinds.Named(kind);
        _connection.Open();

        var plain = Columns(provider, configuration, wrapped.Wrapped, typeKit: false);
        if (plain.Refusal is not null) Assert.Skip($"the wrapped type's model is refused: {plain.Refusal}");

        var valueObject = Columns(provider, configuration, wrapped.ValueObject, typeKit: true);

        valueObject.Refusal.ShouldBeNull("the value object's model is refused where the wrapped type's is not");
        valueObject.Facts[0].ShouldBe(plain.Facts[0], $"{kind} {configuration} on {provider}: the list");

        // A byte[] is a binary column to every provider, one value and no collection; an array of value objects over
        // a byte is a collection like any other. The list of bytes is a collection for both, and is compared above.
        if (wrapped.Wrapped == typeof(byte)) valueObject.Facts[1].ShouldBe(valueObject.Facts[0].Replace("Tags:", "More:"), $"{kind} {configuration} on {provider}: the array, as the list");
        else valueObject.Facts[1].ShouldBe(plain.Facts[1], $"{kind} {configuration} on {provider}: the array");
    }

    public static TheoryData<string, string> StoredCollections()
    {
        var data = new TheoryData<string, string>();
        foreach (var collection in (string[])[.. Configurations, ComplexJson, OwnedJson])
        foreach (var kind in WrappedKinds.Queries)
            data.Add(collection, kind.Name);

        return data;
    }

    /// <summary>On SQLite, with a database: the text in the column, and what a fresh context reads back.</summary>
    [Theory]
    [MemberData(nameof(StoredCollections))]
    public void A_collection_of_value_objects_is_stored_and_read_as_a_collection_of_the_wrapped_type_is(string collection, string kind)
    {
        var wrapped = WrappedKinds.Named(kind);
        _connection.Open();

        var plain = Stored(collection, wrapped, typeKit: false);
        if (plain.Refusal is not null) Assert.Skip($"the wrapped type's model is refused: {plain.Refusal}");

        var valueObject = Stored(collection, wrapped, typeKit: true);

        valueObject.Refusal.ShouldBeNull("the value object's collection is refused where the wrapped type's is not");
        // The array of a byte is the one column that differs by design (a blob for byte[]), so the list alone is compared there.
        var columns = wrapped.Wrapped == typeof(byte) ? 1 : plain.Raw.Length;
        valueObject.Raw.Take(columns).ShouldBe(plain.Raw.Take(columns), $"{kind}, {collection}: the stored text");
        valueObject.Read.ShouldBe(plain.Read, $"{kind}, {collection}: what is read back");
        valueObject.Read.Length.ShouldBe(wrapped.Values.Length, $"{kind}, {collection}: every element comes back");
    }

    /// <summary>A guard against a vacuous run: on SQLite most kinds are stored, so the skips are the exception.</summary>
    [Fact]
    public void Most_kinds_are_cases_on_SQLite()
    {
        _connection.Open();

        var cases = WrappedKinds.Queries.Count(kind => Stored(ByConvention, kind, typeKit: false).Refusal is null);

        cases.ShouldBeGreaterThanOrEqualTo(WrappedKinds.Queries.Length - 4);
    }

    private sealed record Column(string[] Facts, string? Refusal);

    private sealed record Rows(string[] Raw, string[] Read, string? Refusal);

    private Column Columns(string provider, string configuration, Type element, bool typeKit)
    {
        using var db = Create(provider, configuration, element, typeKit);
        try
        {
            var entity = db.GetService<IDesignTimeModel>().Model.FindEntityType(typeof(Tagged<>).MakeGenericType(element))!;

            return new Column([.. new[] { "Tags", "More" }.Select(name =>
            {
                var property = entity.FindProperty(name);
                return property is null
                    ? $"{name}: no property"
                    : $"{name}: primitive collection {property.IsPrimitiveCollection}, column {property.GetColumnType()}, nullable {property.IsColumnNullable()}, "
                    + $"element column {property.GetElementType()?.GetTypeMapping().GetType().Name ?? "none"}";
            })], null);
        }
        catch (Exception exception) when (exception is InvalidOperationException or NotSupportedException or ArgumentException)
        {
            return new Column([], $"{exception.GetType().Name}: {exception.Message}");
        }
    }

    private Rows Stored(string collection, WrappedKind kind, bool typeKit)
    {
        var element = typeKit ? kind.ValueObject : kind.Wrapped;
        object[] values = [.. kind.Values.Select(value => typeKit ? kind.Wrap(value) : value)];

        try
        {
            using (var db = Create("sqlite", collection, element, typeKit))
            {
                db.Database.EnsureDeleted();
                db.Database.EnsureCreated();
                db.Add(collection is ComplexJson or OwnedJson ? NewBasket(element, values) : NewTagged(element, values));
                db.SaveChanges();
            }

            using var read = Create("sqlite", collection, element, typeKit);
            if (collection is ComplexJson or OwnedJson)
            {
                var basket = Set(read, typeof(Basket<>).MakeGenericType(element)).Cast<object>().AsEnumerable().Single();
                var lines = (System.Collections.IEnumerable)basket.GetType().GetProperty("Lines")!.GetValue(basket)!;

                return new Rows(
                    [Raw(read, typeof(Basket<>).MakeGenericType(element), "Lines")],
                    [.. lines.Cast<object>().Select(line => WrappedKind.Text(line.GetType().GetProperty("Sku")!.GetValue(line)))],
                    null);
            }

            var tagged = Set(read, typeof(Tagged<>).MakeGenericType(element)).Cast<object>().AsEnumerable().Single();
            var tags = (System.Collections.IEnumerable)tagged.GetType().GetProperty("Tags")!.GetValue(tagged)!;
            var more = (System.Collections.IEnumerable)tagged.GetType().GetProperty("More")!.GetValue(tagged)!;
            tags.Cast<object>().Select(WrappedKind.Text).ShouldBe(more.Cast<object>().Select(WrappedKind.Text), "the list and the array hold the same");

            return new Rows(
                [Raw(read, typeof(Tagged<>).MakeGenericType(element), "Tags"), Raw(read, typeof(Tagged<>).MakeGenericType(element), "More")],
                [.. tags.Cast<object>().Select(WrappedKind.Text)],
                null);
        }
        catch (Exception exception) when (exception is InvalidOperationException or NotSupportedException or ArgumentException or DbUpdateException or SqliteException)
        {
            return new Rows([], [], $"{exception.GetType().Name}: {exception.GetBaseException().Message}");
        }
    }

    private static object NewTagged(Type element, object[] values)
    {
        var entity = Activator.CreateInstance(typeof(Tagged<>).MakeGenericType(element))!;
        var list = (System.Collections.IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(element))!;
        var array = Array.CreateInstance(element, values.Length);
        for (var index = 0; index < values.Length; index++)
        {
            list.Add(values[index]);
            array.SetValue(values[index], index);
        }

        entity.GetType().GetProperty("Tags")!.SetValue(entity, list);
        entity.GetType().GetProperty("More")!.SetValue(entity, array);
        return entity;
    }

    private static object NewBasket(Type element, object[] values)
    {
        var entity = Activator.CreateInstance(typeof(Basket<>).MakeGenericType(element))!;
        var lines = (System.Collections.IList)entity.GetType().GetProperty("Lines")!.GetValue(entity)!;
        for (var index = 0; index < values.Length; index++)
        {
            var line = Activator.CreateInstance(typeof(Line<>).MakeGenericType(element))!;
            line.GetType().GetProperty("Sku")!.SetValue(line, values[index]);
            line.GetType().GetProperty("Count")!.SetValue(line, index);
            lines.Add(line);
        }

        return entity;
    }

    private static IQueryable Set(DbContext db, Type entity) =>
        (IQueryable)typeof(DbContext).GetMethod(nameof(DbContext.Set), Type.EmptyTypes)!.MakeGenericMethod(entity).Invoke(db, null)!;

    private static string Raw(DbContext db, Type entity, string column)
    {
        using var command = db.Database.GetDbConnection().CreateCommand();
        command.CommandText = $"SELECT \"{column}\" FROM \"{db.Model.FindEntityType(entity)!.GetTableName()}\"";
        return Convert.ToString(command.ExecuteScalar(), System.Globalization.CultureInfo.InvariantCulture) ?? "<null>";
    }

    private CollectionDb Create(string provider, string collection, Type element, bool typeKit)
    {
        // An owned JSON collection without a key is deprecated on EF Core 11, which logs a warning; it still maps, and is a row for as long as it does.
        var builder = TestOptions.For<CollectionDb>().ReplaceService<IModelCacheKeyFactory, CollectionModelCacheKey>();
        builder = provider switch
        {
            "sqlite" => builder.UseSqlite(_connection),
            "npgsql" => builder.UseNpgsql("Host=localhost;Database=none"),
            _ => builder.UseSqlServer("Server=localhost;Database=none"),
        };
        if (typeKit) builder = builder.UseTypeKit();

        return new CollectionDb(builder.Options, collection, element);
    }

    public void Dispose() => _connection.Dispose();

    public sealed class CollectionDb(DbContextOptions<CollectionDb> options, string collection, Type element) : DbContext(options)
    {
        public (string, Type) Key => (collection, element);

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            switch (collection)
            {
                case ComplexJson:
                    modelBuilder.Entity(typeof(Basket<>).MakeGenericType(element)).ComplexCollection(typeof(List<>).MakeGenericType(typeof(Line<>).MakeGenericType(element)), "Lines", lines => lines.ToJson());
                    break;
                case OwnedJson:
                    modelBuilder.Entity(typeof(Basket<>).MakeGenericType(element)).OwnsMany(typeof(Line<>).MakeGenericType(element), "Lines", lines => lines.ToJson());
                    break;
                default:
                    var tagged = modelBuilder.Entity(typeof(Tagged<>).MakeGenericType(element));
                    foreach (var name in (string[])["Tags", "More"])
                    {
                        if (collection == ByPrimitiveCollection) tagged.PrimitiveCollection(name);
                        if (collection == ByProperty) tagged.Property(name);
                    }

                    break;
            }
        }
    }

    public sealed class CollectionModelCacheKey : IModelCacheKeyFactory
    {
        public object Create(DbContext context, bool designTime) => (context.GetType(), ((CollectionDb)context).Key, designTime);
    }
}
