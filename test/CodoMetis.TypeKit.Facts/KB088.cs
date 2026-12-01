using Microsoft.EntityFrameworkCore;

namespace CodoMetis.TypeKit.Facts;

/// <summary>
/// design/knowledge/KB-088: EF's SQL Server provider writes a <see cref="TimeSpan"/> constant as a <c>time</c> literal
/// of its hours, minutes and seconds alone. A constant of a day or more loses its days, 30 hours is <c>'06:00:00'</c>,
/// and a negative one its sign, so the query answers for another value, without an error. The same value as a
/// parameter is refused when the query runs, SqlClient's <see cref="OverflowException"/>. EF Core 10 and 11 answer
/// alike; EF Core 12 throws for the literal (dotnet/efcore#39364), and this fact is re-verified there.
/// </summary>
public sealed class KB088
{
    public sealed class Span
    {
        public int Id { get; set; }

        public TimeSpan Length { get; set; }
    }

    private sealed class Db(DbContextOptions<Db> options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder) => modelBuilder.Entity<Span>();
    }

    private const string Rows = "SELECT [s].[Id], [s].[Length]\nFROM [Span] AS [s]\nWHERE [s].[Length] ";

    private static string Sql(IQueryable<Span> query) => query.ToQueryString().ReplaceLineEndings("\n");

    /// <summary>No server is opened; <c>ToQueryString</c> translates without one.</summary>
    [Fact]
    public void A_constant_of_a_day_or_more_is_a_time_literal_without_its_days()
    {
        using var db = new Db(new DbContextOptionsBuilder<Db>().UseSqlServer("Server=localhost;Database=none").Options);
        var spans = db.Set<Span>();

        Sql(spans.Where(s => s.Length < TimeSpan.FromHours(30))).ShouldBe(Rows + "< '06:00:00'");
        Sql(spans.Where(s => s.Length != TimeSpan.FromDays(1))).ShouldBe(Rows + "<> '00:00:00'");
        Sql(spans.Where(s => s.Length < new TimeSpan(3, 0, 0, 1, 500))).ShouldBe(Rows + "< '00:00:01.5'");
        Sql(spans.Where(s => new[] { TimeSpan.FromHours(30), TimeSpan.FromHours(7) }.Contains(s.Length))).ShouldBe(Rows + "IN ('06:00:00', '07:00:00')");

        var limit = TimeSpan.FromHours(30);
        Sql(spans.Where(s => s.Length < EF.Constant(limit))).ShouldBe(Rows + "< '06:00:00'");

        // A parameter is shown as the same literal; what it is when the query runs is the next fact.
        Sql(spans.Where(s => s.Length < limit)).ShouldBe("DECLARE @limit time = '06:00:00';\n\n" + Rows + "< @limit");

        // The sign is lost as the days are (dotnet/efcore#39222).
        Sql(spans.Where(s => s.Length > TimeSpan.FromHours(-1))).ShouldBe(Rows + "> '01:00:00'");

        // Under a day the literal is the value.
        Sql(spans.Where(s => s.Length < new TimeSpan(23, 59, 59))).ShouldBe(Rows + "< '23:59:59'");
    }

    [Fact, Trait("Needs", "Docker")]
    public async Task The_server_compares_with_the_time_of_day_and_the_same_value_as_a_parameter_is_refused()
    {
        var cancellation = TestContext.Current.CancellationToken;
        await using var db = await SqlServer.ContextAsync(model => model.Entity<Span>());
        TimeSpan[] lengths = [TimeSpan.FromHours(5), TimeSpan.FromHours(7), TimeSpan.FromHours(23)];
        db.AddRange(lengths.Select(length => new Span { Length = length }));
        await db.SaveChangesAsync(cancellation);
        db.ChangeTracker.Clear();

        // Every row is under 30 hours; the server is asked for the rows under six.
        lengths.Where(length => length < TimeSpan.FromHours(30)).ShouldBe(lengths);
        (await db.Set<Span>().Where(s => s.Length < TimeSpan.FromHours(30)).Select(s => s.Length).ToListAsync(cancellation)).ShouldBe([TimeSpan.FromHours(5)]);

        var limit = TimeSpan.FromHours(30);
        var captured = db.Set<Span>().Where(s => s.Length < limit);
        await Should.ThrowAsync<OverflowException>(() => captured.ToListAsync(cancellation));
        var negative = TimeSpan.FromHours(-1);
        await Should.ThrowAsync<OverflowException>(() => db.Set<Span>().Where(s => s.Length > negative).ToListAsync(cancellation));
    }
}
