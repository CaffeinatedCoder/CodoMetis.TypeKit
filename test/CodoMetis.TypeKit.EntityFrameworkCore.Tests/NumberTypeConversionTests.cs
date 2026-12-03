#if NET11_0_OR_GREATER
using System.Globalization;
using System.Numerics;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Microsoft.Extensions.Caching.Memory;

namespace CodoMetis.TypeKit.EntityFrameworkCore.Tests;

/// <summary>
/// The way out of <see cref="NumberTypeMappingTests"/>: a value object over a number type EF Core 11 maps on no
/// provider is stored through a converter the application writes for the value object, for one property or for the
/// type, beside <c>UseTypeKit()</c> (issue 388, KB-090). The column answers as its provider type does, so a text
/// column keeps every value and compares as text. A conversion for the wrapped type reaches no value object, and
/// <c>.Value</c> in a query is refused, never compared as something else.
/// </summary>
public sealed class NumberTypeConversionTests
{
    public sealed class Holder
    {
        public int Id { get; set; }

        public StoredDecimal128 Number { get; set; }
    }

    public sealed class AsText() : ValueConverter<StoredDecimal128, string>(
        number => number.Value.ToString(null, CultureInfo.InvariantCulture),
        text => StoredDecimal128.From(Decimal128.Parse(text, CultureInfo.InvariantCulture)));

    public sealed class AsDecimal() : ValueConverter<StoredDecimal128, decimal>(
        number => (decimal)number.Value,
        number => StoredDecimal128.From((Decimal128)number));

    public sealed class WrappedAsText() : ValueConverter<Decimal128, string>(
        number => number.ToString(null, CultureInfo.InvariantCulture),
        text => Decimal128.Parse(text, CultureInfo.InvariantCulture));

    private sealed class Store(DbContextOptions options, Action<ModelBuilder>? model, Action<ModelConfigurationBuilder>? conventions) : DbContext(options)
    {
        public DbSet<Holder> Holders => Set<Holder>();

        protected override void OnModelCreating(ModelBuilder modelBuilder) => model?.Invoke(modelBuilder);

        protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder) => conventions?.Invoke(configurationBuilder);
    }

    /// <summary>One context type configured several ways, so each store has a model cache of its own.</summary>
    private sealed class Database : IDisposable
    {
        private readonly SqliteConnection _connection = new("DataSource=:memory:");
        private readonly MemoryCache _cache = new(new MemoryCacheOptions());

        public Store Store { get; }

        public Database(Action<ModelBuilder>? model = null, Action<ModelConfigurationBuilder>? conventions = null)
        {
            _connection.Open();
            Store = new Store(TestOptions.For().UseSqlite(_connection).UseMemoryCache(_cache).UseTypeKit().Options, model, conventions);
        }

        public Database With(params string[] numbers)
        {
            Store.Database.EnsureCreated();
            Store.Holders.AddRange(numbers.Select(number => new Holder { Number = Of(number) }));
            Store.SaveChanges();
            Store.ChangeTracker.Clear();
            return this;
        }

        public void Dispose()
        {
            Store.Dispose();
            _cache.Dispose();
            _connection.Dispose();
        }
    }

    private static StoredDecimal128 Of(string text) => StoredDecimal128.From(Decimal128.Parse(text, CultureInfo.InvariantCulture));

    private static string Text(StoredDecimal128 number) => number.Value.ToString(null, CultureInfo.InvariantCulture);

    private static readonly Action<ModelBuilder> TextColumn = model => model.Entity<Holder>().Property(holder => holder.Number).HasConversion<AsText>();

    private static readonly Action<ModelBuilder> DecimalColumn = model => model.Entity<Holder>().Property(holder => holder.Number).HasConversion<AsDecimal>();

    public static TheoryData<string> Routes => ["for the property", "for the value object's type"];

    [Theory]
    [MemberData(nameof(Routes))]
    public void A_converter_for_the_value_object_stores_it_as_text_and_reads_every_value_back(string route)
    {
        using var database = route == "for the property"
            ? new Database(TextColumn)
            : new Database(conventions: conventions => conventions.Properties<StoredDecimal128>().HaveConversion<AsText>());
        database.With("1.50", "-2", "10", "1E+40", "1E-34");

        database.Store.Model.FindEntityType(typeof(Holder))!.FindProperty(nameof(Holder.Number))!.GetColumnType().ShouldBe("TEXT");
        database.Store.Holders.OrderBy(holder => holder.Id).AsEnumerable().Select(holder => Text(holder.Number))
                .ShouldBe(["1.50", "-2", "10", "1E+40", "1E-34"]);
    }

    [Fact]
    public void A_provider_type_alone_is_refused_as_for_the_wrapped_type()
    {
        using var database = new Database(model => model.Entity<Holder>().Property(holder => holder.Number).HasConversion<string>());

        Should.Throw<InvalidOperationException>(() => database.Store.Model).Message
              .ShouldContain("The 'StoredDecimal128' property 'Holder.Number' could not be mapped because the database provider does not support this type");
    }

    [Fact]
    public void A_conversion_for_the_wrapped_type_reaches_no_value_object()
    {
        using var database = new Database(conventions: conventions => conventions.Properties<Decimal128>().HaveConversion<WrappedAsText>());

        Should.Throw<InvalidOperationException>(() => database.Store.Model).Message
              .ShouldContain("'Holder.Number' could not be mapped because it is of type 'StoredDecimal128'");
    }

    [Fact]
    public void A_text_column_compares_as_text_where_memory_compares_numbers()
    {
        using var database = new Database(TextColumn).With("1.50", "-2", "10", "9");
        var onePointFive = Of("1.5");

        (Of("1.50") == onePointFive).ShouldBeTrue();
        database.Store.Holders.Where(holder => holder.Number == onePointFive).ShouldBeEmpty();
        database.Store.Holders.OrderBy(holder => holder.Number).AsEnumerable().Select(holder => Text(holder.Number)).ShouldBe(["-2", "1.50", "10", "9"]);
    }

    [Fact]
    public void A_decimal_column_compares_as_a_number_and_refuses_a_value_past_a_decimal()
    {
        using var database = new Database(DecimalColumn).With("1.50", "-2", "10", "9");
        var onePointFive = Of("1.5");

        database.Store.Holders.Where(holder => holder.Number == onePointFive).Count().ShouldBe(1);
        database.Store.Holders.OrderBy(holder => holder.Number).AsEnumerable().Select(holder => (decimal)holder.Number.Value).ShouldBe([-2m, 1.5m, 9m, 10m]);

        database.Store.Holders.Add(new Holder { Number = Of("1E+40") });
        Should.Throw<DbUpdateException>(() => database.Store.SaveChanges()).InnerException.ShouldBeOfType<OverflowException>();
    }

    public static TheoryData<string> Columns => ["text", "decimal"];

    /// <summary>
    /// <c>.Value</c> is translated for the converter <c>UseTypeKit()</c> sets. Under the application's own it is refused:
    /// on a text column it would otherwise compare a number as text.
    /// </summary>
    [Theory]
    [MemberData(nameof(Columns))]
    public void Value_in_a_query_is_refused_under_the_application_s_converter(string column)
    {
        using var database = new Database(column == "text" ? TextColumn : DecimalColumn).With("1.50");
        var onePointFive = Decimal128.Parse("1.5", CultureInfo.InvariantCulture);

        Should.Throw<InvalidOperationException>(() => database.Store.Holders.Where(holder => holder.Number.Value == onePointFive).ToList())
              .Message.ShouldContain("could not be translated");
        Should.Throw<InvalidOperationException>(() => database.Store.Holders.OrderBy(holder => holder.Number.Value).ToList())
              .Message.ShouldContain("could not be translated");
    }
}
#endif
