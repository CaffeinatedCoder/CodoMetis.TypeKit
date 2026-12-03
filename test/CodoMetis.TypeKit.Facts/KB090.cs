#if NET11_0_OR_GREATER
using System.Globalization;
using System.Numerics;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace CodoMetis.TypeKit.Facts;

/// <summary>
/// design/knowledge/KB-090: EF Core 11 maps a <see cref="Decimal128"/> property through a value converter the model
/// names and through nothing less, and what the column then answers is the provider type's: a text column keeps
/// every value and compares as text, a <see cref="decimal"/> column compares as a number and keeps only what a
/// <see cref="decimal"/> holds. Measured here on SQLite; the entry has PostgreSQL and SQL Server.
/// </summary>
public sealed class KB090
{
    public sealed class Row
    {
        public int Id { get; set; }

        public Decimal128 Number { get; set; }
    }

    /// <summary>A struct with one member, as a value object is to EF: a conversion for the member's type is none for it.</summary>
    public readonly record struct Wrapper(Decimal128 Value);

    public sealed class WrapperRow
    {
        public int Id { get; set; }

        public Wrapper Number { get; set; }
    }

    public sealed class AsText() : ValueConverter<Decimal128, string>(
        number => number.ToString(null, CultureInfo.InvariantCulture),
        text => Decimal128.Parse(text, CultureInfo.InvariantCulture));

    public sealed class AsDecimal() : ValueConverter<Decimal128, decimal>(number => (decimal)number, number => (Decimal128)number);

    private sealed class Db<TRow>(DbContextOptions options, Action<ModelBuilder>? model, Action<ModelConfigurationBuilder>? conventions) : DbContext(options)
        where TRow : class
    {
        public DbSet<TRow> Rows => Set<TRow>();

        protected override void OnModelCreating(ModelBuilder modelBuilder) => model?.Invoke(modelBuilder);

        protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder) => conventions?.Invoke(configurationBuilder);
    }

    /// <summary>Each model is built by a service provider of its own, since one context type is configured several ways.</summary>
    private static Db<TRow> Create<TRow>(SqliteConnection connection, Action<ModelBuilder>? model = null, Action<ModelConfigurationBuilder>? conventions = null)
        where TRow : class =>
        new(new DbContextOptionsBuilder().UseSqlite(connection).EnableServiceProviderCaching(false).Options, model, conventions);

    private static SqliteConnection Open()
    {
        var connection = new SqliteConnection("DataSource=:memory:");
        connection.Open();
        return connection;
    }

    private static Decimal128 Number(string text) => Decimal128.Parse(text, CultureInfo.InvariantCulture);

    private static string Text(Decimal128 number) => number.ToString(null, CultureInfo.InvariantCulture);

    private static readonly Action<ModelBuilder> TextColumn = model => model.Entity<Row>().Property(row => row.Number).HasConversion<AsText>();

    private static readonly Action<ModelBuilder> DecimalColumn = model => model.Entity<Row>().Property(row => row.Number).HasConversion<AsDecimal>();

    private static Db<Row> Filled(SqliteConnection connection, Action<ModelBuilder> model, params string[] numbers)
    {
        var db = Create<Row>(connection, model);
        db.Database.EnsureCreated();
        db.Rows.AddRange(numbers.Select(number => new Row { Number = Number(number) }));
        db.SaveChanges();
        db.ChangeTracker.Clear();
        return db;
    }

    [Fact]
    public void A_provider_type_alone_names_no_converter_and_the_model_is_refused()
    {
        using var connection = Open();

        using var plain = Create<Row>(connection);
        Should.Throw<InvalidOperationException>(() => plain.Model).Message
              .ShouldContain("'Row.Number' could not be mapped because it is of type 'Decimal128'");

        using var asString = Create<Row>(connection, model => model.Entity<Row>().Property(row => row.Number).HasConversion<string>());
        Should.Throw<InvalidOperationException>(() => asString.Model).Message
              .ShouldContain("could not be mapped because the database provider does not support this type");

        using var asDecimal = Create<Row>(connection, model => model.Entity<Row>().Property(row => row.Number).HasConversion<decimal>());
        Should.Throw<InvalidOperationException>(() => asDecimal.Model).Message
              .ShouldContain("could not be mapped because the database provider does not support this type");
    }

    [Fact]
    public void A_converter_maps_it_for_one_property_or_for_the_type()
    {
        using var connection = Open();

        using var property = Create<Row>(connection, TextColumn);
        property.Model.FindEntityType(typeof(Row))!.FindProperty(nameof(Row.Number))!.GetColumnType().ShouldBe("TEXT");

        using var type = Create<Row>(connection, conventions: conventions => conventions.Properties<Decimal128>().HaveConversion<AsText>());
        type.Model.FindEntityType(typeof(Row))!.FindProperty(nameof(Row.Number))!.GetTypeMapping().Converter.ShouldBeOfType<AsText>();
    }

    [Fact]
    public void A_conversion_for_the_type_is_none_for_a_struct_that_wraps_it()
    {
        using var connection = Open();
        using var db = Create<WrapperRow>(connection, conventions: conventions => conventions.Properties<Decimal128>().HaveConversion<AsText>());

        Should.Throw<InvalidOperationException>(() => db.Model).Message
              .ShouldContain("'WrapperRow.Number' could not be mapped because it is of type 'Wrapper'");
    }

    [Fact]
    public void A_text_column_keeps_every_value_as_it_was_written()
    {
        using var connection = Open();
        using var db = Filled(connection, TextColumn, "1.50", "-2", "10", "1E+40", "1E-34");

        db.Rows.OrderBy(row => row.Id).AsEnumerable().Select(row => Text(row.Number)).ShouldBe(["1.50", "-2", "10", "1E+40", "1E-34"]);
    }

    [Fact]
    public void A_text_column_compares_as_text()
    {
        using var connection = Open();
        using var db = Filled(connection, TextColumn, "1.50", "-2", "10", "9");
        var onePointFive = Number("1.5");

        (Number("1.50") == onePointFive).ShouldBeTrue();
        db.Rows.Where(row => row.Number == onePointFive).ShouldBeEmpty();
        db.Rows.Where(row => row.Number == onePointFive).ToQueryString().ShouldContain("WHERE \"r\".\"Number\" = @onePointFive");

        // In memory -2, 1.50, 9, 10. As text '-' sorts first, and "10" before "9".
        db.Rows.OrderBy(row => row.Number).AsEnumerable().Select(row => Text(row.Number)).ShouldBe(["-2", "1.50", "10", "9"]);
        db.Rows.Where(row => row.Number > onePointFive).AsEnumerable().Select(row => Text(row.Number)).ShouldBe(["1.50", "10", "9"], ignoreOrder: true);
    }

    [Fact]
    public void A_decimal_column_compares_as_a_number_and_holds_what_a_decimal_holds()
    {
        using var connection = Open();
        using var db = Filled(connection, DecimalColumn, "1.50", "-2", "10", "9", "1E-34");
        var onePointFive = Number("1.5");

        db.Rows.Where(row => row.Number == onePointFive).Count().ShouldBe(1);
        db.Rows.OrderBy(row => row.Number).AsEnumerable().Select(row => (decimal)row.Number).ShouldBe([-2m, 0m, 1.5m, 9m, 10m]);
        db.Rows.Where(row => row.Number > onePointFive).AsEnumerable().Select(row => (decimal)row.Number).ShouldBe([9m, 10m], ignoreOrder: true);

        // 1E-34 is below a decimal's scale and is written as zero, with no error.
        db.Rows.OrderBy(row => row.Id).AsEnumerable().Last().Number.ShouldBe(Number("0"));

        // 1E+40 is past a decimal's range, and the write throws.
        db.Rows.Add(new Row { Number = Number("1E+40") });
        Should.Throw<DbUpdateException>(() => db.SaveChanges()).InnerException.ShouldBeOfType<OverflowException>();
    }
}
#endif
