using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace CodoMetis.TypeKit.Facts;

/// <summary>
/// design/knowledge/KB-051: EF maps a <see cref="TimeSpan"/> to SQL Server's <c>time</c>, which holds less than a day.
/// In a column, <c>SaveChanges</c> refuses a value of a day or more. In a JSON column, of an owned type or a complex
/// one, the value is written in the format <c>"g"</c>, 26 hours as <c>"1:2:00:00"</c>, and a query that reads the
/// property converts that text to <c>time</c>, which takes the four parts for hours, minutes, seconds and
/// milliseconds: it answers <c>01:02:00</c>, without an error, and a filter compares that value, where the entity
/// materialized whole reads <c>1.02:00:00</c>.
/// </summary>
[Trait("Needs", "Docker")]
public sealed class KB051
{
    public sealed class Span
    {
        public int Id { get; set; }

        public TimeSpan Length { get; set; }
    }

    public abstract class Holder
    {
        public int Id { get; set; }

        public Spans Doc { get; set; } = new();
    }

    /// <summary><c>OwnsOne(…).ToJson()</c>.</summary>
    public sealed class Owner : Holder;

    /// <summary><c>ComplexProperty(…).ToJson()</c>.</summary>
    public sealed class Complex : Holder;

    public sealed class Spans
    {
        public TimeSpan Length { get; set; }
    }

    private static void Model(ModelBuilder model)
    {
        model.Entity<Owner>().OwnsOne(h => h.Doc, doc => doc.ToJson());
        model.Entity<Complex>().ComplexProperty(h => h.Doc, doc => doc.ToJson());
    }

    [Fact]
    public async Task A_time_column_refuses_a_day_or_more()
    {
        var cancellation = TestContext.Current.CancellationToken;
        await using var db = await SqlServer.ContextAsync(model => model.Entity<Span>());
        db.Model.FindEntityType(typeof(Span))!.FindProperty(nameof(Span.Length))!.GetColumnType().ShouldBe("time");

        db.Add(new Span { Length = TimeSpan.FromHours(26) });
        (await Should.ThrowAsync<DbUpdateException>(() => db.SaveChangesAsync(cancellation))).InnerException.ShouldBeOfType<OverflowException>();
    }

    [Fact]
    public Task A_day_or_more_in_an_owned_type_s_JSON_column_is_misread_by_a_query() =>
        A_day_or_more_is_misread_by_a_query<Owner>("SELECT [Doc] AS [Value] FROM [Owner]");

    [Fact]
    public Task A_day_or_more_in_a_complex_type_s_JSON_column_is_misread_by_a_query() =>
        A_day_or_more_is_misread_by_a_query<Complex>("SELECT [Doc] AS [Value] FROM [Complex]");

    private static async Task A_day_or_more_is_misread_by_a_query<THolder>(string stored) where THolder : Holder, new()
    {
        var cancellation = TestContext.Current.CancellationToken;
        await using var db = await SqlServer.ContextAsync(Model);
        db.Add(new THolder { Doc = new Spans { Length = TimeSpan.FromHours(26) } });
        await db.SaveChangesAsync(cancellation);
        db.ChangeTracker.Clear();

        // The text is the format "g", whose days end in a colon, and not the constant format's "1.02:00:00".
        (await db.Database.SqlQueryRaw<string>(stored).SingleAsync(cancellation)).ShouldBe("""{"Length":"1:2:00:00"}""");

        var read = db.Set<THolder>().Select(h => h.Doc.Length);
        read.ToQueryString().ShouldStartWith("SELECT CAST(JSON_VALUE([");
        read.ToQueryString().ShouldContain("].[Doc], '$.Length') AS time)");
        (await read.SingleAsync(cancellation)).ShouldBe(new TimeSpan(1, 2, 0));

        // A filter compares the value the server read: 26 hours is under two.
        (await db.Set<THolder>().CountAsync(h => h.Doc.Length < TimeSpan.FromHours(2), cancellation)).ShouldBe(1);
        (await db.Set<THolder>().CountAsync(h => h.Doc.Length > TimeSpan.FromHours(2), cancellation)).ShouldBe(0);

        (await db.Set<THolder>().SingleAsync(cancellation)).Doc.Length.ShouldBe(TimeSpan.FromHours(26));
    }

    /// <summary>The four parts of the text are the server's hours, minutes, seconds and milliseconds; a text it cannot read that way is refused.</summary>
    [Fact]
    public async Task The_server_reads_the_days_as_hours_and_the_seconds_as_milliseconds_or_refuses_the_text()
    {
        var cancellation = TestContext.Current.CancellationToken;
        await using var db = await SqlServer.ContextAsync(Model);

        async Task<IQueryable<TimeSpan>> Stored(TimeSpan length, string text)
        {
            var owner = new Owner { Doc = new Spans { Length = length } };
            db.Add(owner);
            await db.SaveChangesAsync(cancellation);
            db.ChangeTracker.Clear();
            (await db.Database.SqlQuery<string>($"SELECT [Doc] AS [Value] FROM [Owner] WHERE [Id] = {owner.Id}").SingleAsync(cancellation)).ShouldBe($$"""{"Length":"{{text}}"}""");
            (await db.Set<Owner>().AsNoTracking().SingleAsync(o => o.Id == owner.Id, cancellation)).Doc.Length.ShouldBe(length);

            return db.Set<Owner>().Where(o => o.Id == owner.Id).Select(o => o.Doc.Length);
        }

        (await (await Stored(TimeSpan.FromHours(23), "23:00:00")).SingleAsync(cancellation)).ShouldBe(TimeSpan.FromHours(23));
        (await (await Stored(new TimeSpan(1, 2, 3, 4), "1:2:03:04")).SingleAsync(cancellation)).ShouldBe(new TimeSpan(0, 1, 2, 3, 4));

        const string refused = "Conversion failed when converting date and/or time from character string";
        var month = await Stored(TimeSpan.FromDays(30), "30:0:00:00");
        (await Should.ThrowAsync<SqlException>(() => month.SingleAsync(cancellation))).Message.ShouldContain(refused);
        var fraction = await Stored(new TimeSpan(1, 2, 3, 4, 500), "1:2:03:04.5");
        (await Should.ThrowAsync<SqlException>(() => fraction.SingleAsync(cancellation))).Message.ShouldContain(refused);
        var negative = await Stored(TimeSpan.FromHours(-2), "-2:00:00");
        (await Should.ThrowAsync<SqlException>(() => negative.SingleAsync(cancellation))).Message.ShouldContain(refused);
    }
}
