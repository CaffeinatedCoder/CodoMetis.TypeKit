using Microsoft.EntityFrameworkCore;

namespace CodoMetis.TypeKit.Facts;

/// <summary>
/// design/knowledge/KB-064: SQL Server's <c>GREATEST</c> and <c>LEAST</c> leave a NULL argument out, so a row
/// without a value answers the other argument, where in memory and on SQLite it answers no value.
/// </summary>
[Trait("Needs", "Docker")]
public sealed class KB064
{
    public sealed class Measured
    {
        public int Id { get; set; }

        public int? Left { get; set; }
    }

    [Fact]
    public async Task Greatest_and_least_leave_a_null_out()
    {
        var cancellation = TestContext.Current.CancellationToken;
        await using var db = await SqlServer.ContextAsync(model => model.Entity<Measured>(), sql => sql.UseCompatibilityLevel(160));
        db.AddRange(new Measured { Left = null }, new Measured { Left = 10 });
        await db.SaveChangesAsync(cancellation);

        int? seven = 7;
        (await db.Set<Measured>().OrderBy(m => m.Id).Select(m => EF.Functions.Greatest(m.Left, seven)).ToListAsync(cancellation)).ShouldBe([7, 10]);
        (await db.Set<Measured>().OrderBy(m => m.Id).Select(m => EF.Functions.Least(m.Left, seven)).ToListAsync(cancellation)).ShouldBe([7, 7]);
    }
}
