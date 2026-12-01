using Microsoft.EntityFrameworkCore;

namespace CodoMetis.TypeKit.Facts;

/// <summary>
/// design/knowledge/KB-087: at compatibility level 170 EF Core 11 translates <c>Contains(null)</c> over a json primitive
/// collection of nullable numbers to <c>CASE WHEN NULL IS NULL THEN NULL ELSE JSON_CONTAINS(…) END = 1</c>, which answers
/// no row, where memory answers the rows holding a null; <c>Where(e =&gt; e == null).Any()</c> answers them.
/// </summary>
[Trait("Needs", "Docker")]
public sealed class KB087
{
    public sealed class Measured
    {
        public int Id { get; set; }

        public List<int?> Numbers { get; set; } = [];
    }

    [Fact]
    public async Task Contains_null_over_a_json_collection()
    {
        var cancellation = TestContext.Current.CancellationToken;
        await using var db = await SqlServer.ContextAsync(model => model.Entity<Measured>(), sql => sql.UseCompatibilityLevel(170), sqlServer2025: true);
        db.AddRange(new Measured { Numbers = [7, null] }, new Measured { Numbers = [7] });
        await db.SaveChangesAsync(cancellation);
        int? none = null;

        var contains = db.Set<Measured>().Where(m => m.Numbers.Contains(none));
#if NET11_0_OR_GREATER
        contains.ToQueryString().ShouldContain("JSON_CONTAINS([m].[Numbers], @none)");
        (await contains.CountAsync(cancellation)).ShouldBe(0);
#else
        (await contains.CountAsync(cancellation)).ShouldBe(1);
#endif
        (await db.Set<Measured>().CountAsync(m => m.Numbers.Where(n => n == none).Any(), cancellation)).ShouldBe(1);
    }
}
