using Microsoft.EntityFrameworkCore;

namespace CodoMetis.TypeKit.Facts;

/// <summary>
/// design/knowledge/KB-065: SQL Server orders NULL before every value, so the first row by a nullable column is
/// the one without a value, where <c>MinBy</c> in memory leaves that row out.
/// </summary>
[Trait("Needs", "Docker")]
public sealed class KB065
{
    public sealed class Measured
    {
        public int Id { get; set; }

        public int? Left { get; set; }
    }

    [Fact]
    public async Task The_first_row_by_a_nullable_column_is_the_one_without_a_value()
    {
        var cancellation = TestContext.Current.CancellationToken;
        await using var db = await SqlServer.ContextAsync(model => model.Entity<Measured>());
        Measured[] rows = [new() { Left = 10 }, new() { Left = null }, new() { Left = 7 }];
        db.AddRange(rows);
        await db.SaveChangesAsync(cancellation);

        (await db.Set<Measured>().OrderBy(m => m.Left).Select(m => m.Left).FirstAsync(cancellation)).ShouldBeNull();
        rows.MinBy(m => m.Left)!.Left.ShouldBe(7);
    }
}
