using System.Linq.Expressions;
using CodoMetis.TypeKit.EntityFrameworkCore.Tests.Variants;
using Microsoft.EntityFrameworkCore;

namespace CodoMetis.TypeKit.EntityFrameworkCore.Tests;

/// <summary>
/// KB-088: until EF Core 12, EF writes a <see cref="TimeSpan"/> constant of a day or more as a SQL Server <c>time</c>
/// literal without its days, 30 hours as <c>'06:00:00'</c>, and SqlClient refuses the same value as a parameter. A
/// value object over a <see cref="TimeSpan"/> is compared with such a constant as the plain <see cref="TimeSpan"/>
/// column beside it is: the same SQL, the same rows, the same refusal, through each way a query reaches the value.
/// </summary>
/// <remarks>
/// The query catalogue cannot hold this: its literal is the kind's middle value, ten hours, and SQL Server refuses a
/// <see cref="TimeSpan"/> table its 26-hour row before any of its queries runs (KB-051).
/// </remarks>
[Collection(SqlServerCollection.Name)]
[Trait("Needs", "Docker")]
public sealed class SqlServerTimeSpanConstantTests(SqlServer server)
{
    public sealed class Shift
    {
        public int Id { get; set; }

        public WrapsTimeSpan Length { get; set; }

        public WrapsTimeSpan? Break { get; set; }

        public TimeSpan PlainLength { get; set; }

        public TimeSpan? PlainBreak { get; set; }
    }

    private sealed class Db(DbContextOptions<Db> options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder) => modelBuilder.Entity<Shift>();
    }

    private async Task<Db> CreateAsync()
    {
        var db = new Db(TestOptions.For<Db>().UseSqlServer(await server.DatabaseAsync("typekit_time_constants")).UseTypeKit().Options);
        await db.Database.EnsureCreatedAsync(TestContext.Current.CancellationToken);
        return db;
    }

    /// <summary>The rows, in hours. Every one is under 30 hours, and none is 30 hours.</summary>
    private static readonly int[] Stored = [5, 6, 7, 23];

    /// <summary>
    /// A way a query compares the value object with a constant of 30 hours, the same comparison of the plain column,
    /// and the rows SQL Server answers, which are those of a comparison with six hours.
    /// </summary>
    private sealed record Comparison(Expression<Func<Shift, bool>> ValueObject, Expression<Func<Shift, bool>> Plain, int[] Answered);

    private static Comparison Through(string accessor) => accessor switch
    {
        "Value"         => new(s => s.Length.Value < TimeSpan.FromHours(30), s => s.PlainLength < TimeSpan.FromHours(30), [5]),
        "GetValue()"    => new(s => s.Length.GetValue() < TimeSpan.FromHours(30), s => s.PlainLength < TimeSpan.FromHours(30), [5]),
        "ValueOrNull()" => new(s => s.Break.ValueOrNull() < TimeSpan.FromHours(30), s => s.PlainBreak < TimeSpan.FromHours(30), [5]),
        "itself"        => new(s => s.Length == WrapsTimeSpan.From(TimeSpan.FromHours(30)), s => s.PlainLength == TimeSpan.FromHours(30), [6]),
        "itself, in a list" => new(s => new[] { WrapsTimeSpan.From(TimeSpan.FromHours(30)), WrapsTimeSpan.From(TimeSpan.FromHours(7)) }.Contains(s.Length),
                                   s => new[] { TimeSpan.FromHours(30), TimeSpan.FromHours(7) }.Contains(s.PlainLength), [6, 7]),
        _ => throw new ArgumentOutOfRangeException(nameof(accessor), accessor, null),
    };

    [Theory]
    [InlineData("Value")]
    [InlineData("GetValue()")]
    [InlineData("ValueOrNull()")]
    [InlineData("itself")]
    [InlineData("itself, in a list")]
    public async Task A_constant_of_a_day_or_more_is_compared_as_the_plain_TimeSpan_column_s_is(string accessor)
    {
        var cancellation = TestContext.Current.CancellationToken;
        var comparison = Through(accessor);
        await using var db = await CreateAsync();
        await db.Set<Shift>().ExecuteDeleteAsync(cancellation);
        db.AddRange(Stored.Select(hours => TimeSpan.FromHours(hours)).Select(length => new Shift
        {
            Length = WrapsTimeSpan.From(length), Break = WrapsTimeSpan.From(length), PlainLength = length, PlainBreak = length,
        }));
        await db.SaveChangesAsync(cancellation);
        db.ChangeTracker.Clear();

        var sql = Columns(db.Set<Shift>().Where(comparison.ValueObject).ToQueryString());
        sql.ShouldBe(Columns(db.Set<Shift>().Where(comparison.Plain).ToQueryString()), $"through {accessor}, the SQL of the same comparison of the plain column");
        sql.ShouldContain("'06:00:00'", customMessage: "KB-088: 30 hours, without its day");
        sql.ShouldNotContain("@", customMessage: "a constant, and no parameter");

        Task<List<int>> Hours(Expression<Func<Shift, bool>> filter) =>
            db.Set<Shift>().Where(filter).OrderBy(s => s.PlainLength).Select(s => s.PlainLength.Hours).ToListAsync(cancellation);

        (await Hours(comparison.ValueObject)).ShouldBe(comparison.Answered);
        (await Hours(comparison.Plain)).ShouldBe(comparison.Answered);

        // Not memory's rows, so a provider that starts to answer for 30 hours is noticed here.
        var plain = comparison.Plain.Compile();
        Stored.Where(hours => plain(new Shift { PlainLength = TimeSpan.FromHours(hours), PlainBreak = TimeSpan.FromHours(hours) })).ShouldNotBe(comparison.Answered);
    }

    /// <summary>The same value as a parameter never reaches the server, for the value object as for the plain column.</summary>
    [Fact]
    public async Task A_parameter_of_a_day_or_more_is_refused_as_the_plain_TimeSpan_column_s_is()
    {
        var cancellation = TestContext.Current.CancellationToken;
        await using var db = await CreateAsync();
        var limit = TimeSpan.FromHours(30);
        var wrapped = WrapsTimeSpan.From(limit);

        await Should.ThrowAsync<OverflowException>(() => db.Set<Shift>().Where(s => s.PlainLength < limit).ToListAsync(cancellation));
        await Should.ThrowAsync<OverflowException>(() => db.Set<Shift>().Where(s => s.Length.Value < limit).ToListAsync(cancellation));
        await Should.ThrowAsync<OverflowException>(() => db.Set<Shift>().Where(s => s.Break.ValueOrNull() < limit).ToListAsync(cancellation));
        await Should.ThrowAsync<OverflowException>(() => db.Set<Shift>().Where(s => s.Length == wrapped).ToListAsync(cancellation));
    }

    /// <summary>The SQL with the plain columns named as the value object's are.</summary>
    private static string Columns(string sql) =>
        sql.ReplaceLineEndings("\n").Replace("[PlainLength]", "[Length]", StringComparison.Ordinal).Replace("[PlainBreak]", "[Break]", StringComparison.Ordinal);
}
