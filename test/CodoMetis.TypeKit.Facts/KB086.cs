using Microsoft.EntityFrameworkCore;

namespace CodoMetis.TypeKit.Facts;

/// <summary>
/// design/knowledge/KB-086: at compatibility level 170 EF Core 11 stores a primitive collection as <c>json</c> and
/// translates <c>Contains</c> over it, and <c>Any(e =&gt; e == x)</c>, to <c>JSON_CONTAINS</c>, which SQL Server 2025
/// refuses for a <c>datetime2</c>, a <c>uniqueidentifier</c> or a <c>float</c> item; <c>Where(e =&gt; e == x).Any()</c>
/// stays an <c>EXISTS</c> over <c>OPENJSON</c>. A constant date, written as a text literal, finds no row. EF Core 10 translates <c>Contains</c> over <c>OPENJSON</c> at that level.
/// </summary>
[Trait("Needs", "Docker")]
public sealed class KB086
{
    public sealed class Measured
    {
        public int Id { get; set; }

        public List<int> Numbers { get; set; } = [];

        public List<DateTime> Dates { get; set; } = [];

        public List<Guid> Guids { get; set; } = [];

        public List<double> Ratios { get; set; } = [];
    }

    private static readonly Guid Guid = Guid.Parse("00000002-0000-0000-0000-000000000002");

    private static async Task<SqlServerDb> SeededAsync()
    {
        var db = await SqlServer.ContextAsync(model => model.Entity<Measured>(), sql => sql.UseCompatibilityLevel(170), sqlServer2025: true);
        db.Add(new Measured { Numbers = [7], Dates = [new DateTime(2026, 1, 10)], Guids = [Guid], Ratios = [2.25] });
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        return db;
    }

    [Fact]
    public async Task At_level_170_a_primitive_collection_is_a_json_column()
    {
        await using var db = await SeededAsync();

        db.Model.FindEntityType(typeof(Measured))!.FindProperty(nameof(Measured.Numbers))!.GetColumnType().ShouldBe("json");
    }

#if NET11_0_OR_GREATER
    [Fact]
    public async Task EF_Core_11_writes_JSON_CONTAINS_which_answers_a_number_and_is_refused_for_a_date_a_guid_and_a_float()
    {
        var cancellation = TestContext.Current.CancellationToken;
        await using var db = await SeededAsync();
        int number = 7;
        var date = new DateTime(2026, 1, 10);
        var guid = Guid;
        double ratio = 2.25;

        var numbers = db.Set<Measured>().Where(m => m.Numbers.Contains(number));
        numbers.ToQueryString().ShouldContain("JSON_CONTAINS([m].[Numbers], @number) = 1");
        (await numbers.CountAsync(cancellation)).ShouldBe(1);

        db.Set<Measured>().Where(m => m.Dates.Any(d => d == date)).ToQueryString().ShouldContain("JSON_CONTAINS([m].[Dates], @date) = 1");
        (await Should.ThrowAsync<Microsoft.Data.SqlClient.SqlException>(() => db.Set<Measured>().CountAsync(m => m.Dates.Contains(date), cancellation)))
            .Message.ShouldContain("Argument data type datetime2 is invalid for argument 2 of json_contains function");
        (await Should.ThrowAsync<Microsoft.Data.SqlClient.SqlException>(() => db.Set<Measured>().CountAsync(m => m.Guids.Contains(guid), cancellation)))
            .Message.ShouldContain("Argument data type uniqueidentifier is invalid for argument 2 of json_contains function");
        (await Should.ThrowAsync<Microsoft.Data.SqlClient.SqlException>(() => db.Set<Measured>().CountAsync(m => m.Ratios.Contains(ratio), cancellation)))
            .Message.ShouldContain("Argument data type float is invalid for argument 2 of json_contains function");
    }

    /// <summary>A constant item, as in a query filter, is written as a text literal, which finds no date: no error, no row.</summary>
    [Fact]
    public async Task A_date_written_as_a_literal_finds_no_row()
    {
        await using var db = await SeededAsync();

        var query = db.Set<Measured>().Where(m => m.Dates.Contains(new DateTime(2026, 1, 10)));

        query.ToQueryString().ShouldContain("JSON_CONTAINS([m].[Dates], '2026-01-10T00:00:00.0000000') = 1");
        (await query.CountAsync(TestContext.Current.CancellationToken)).ShouldBe(0);
    }

    [Fact]
    public async Task Where_then_Any_stays_an_EXISTS_over_OPENJSON_and_answers_a_date()
    {
        await using var db = await SeededAsync();
        var date = new DateTime(2026, 1, 10);

        var query = db.Set<Measured>().Where(m => m.Dates.Where(d => d == date).Any());

        query.ToQueryString().ShouldContain("FROM OPENJSON([m].[Dates])");
        (await query.CountAsync(TestContext.Current.CancellationToken)).ShouldBe(1);
    }
#else
    [Fact]
    public async Task EF_Core_10_translates_Contains_over_OPENJSON_and_answers_a_date()
    {
        await using var db = await SeededAsync();
        var date = new DateTime(2026, 1, 10);

        var query = db.Set<Measured>().Where(m => m.Dates.Contains(date));

        query.ToQueryString().ShouldContain("OPENJSON([m].[Dates])");
        (await query.CountAsync(TestContext.Current.CancellationToken)).ShouldBe(1);
    }
#endif
}
