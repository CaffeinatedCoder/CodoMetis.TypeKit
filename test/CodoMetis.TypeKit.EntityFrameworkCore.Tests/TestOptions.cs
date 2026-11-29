using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Caching.Memory;

namespace CodoMetis.TypeKit.EntityFrameworkCore.Tests;

/// <summary>Where the options of every context of this project begin.</summary>
/// <remarks>
/// <para>
/// The suite's models need more than the twenty internal service providers EF warns about, all in one process, and
/// EF raises <see cref="CoreEventId.ManyServiceProvidersCreatedWarning"/> as an error for whichever configuration is
/// the first to be built after the twentieth. Which one that is follows the order the test classes run in: SQL
/// Server's contexts at first, every PostgreSQL case of the query catalogue once the tests ran for two targets side
/// by side (6505 on Linux, pull request 287), then the column facets' on <c>net11.0</c> alone (issue 290).
/// </para>
/// <para>
/// So no context takes the warning for an error, and the rule is here and nowhere else: a builder made past this
/// class is refused by <c>EfCoreTestOptionsTests</c> in the conventions.
/// </para>
/// </remarks>
internal static class TestOptions
{
    public static DbContextOptionsBuilder<TContext> For<TContext>() where TContext : DbContext =>
        new DbContextOptionsBuilder<TContext>().ConfigureWarnings(NoErrorPastTheTwentieth);

    /// <summary>For a context whose type is known only at run time.</summary>
    public static DbContextOptionsBuilder For() =>
        new DbContextOptionsBuilder().ConfigureWarnings(NoErrorPastTheTwentieth);

    private static void NoErrorPastTheTwentieth(WarningsConfigurationBuilder warnings) => warnings.Ignore(CoreEventId.ManyServiceProvidersCreatedWarning);
}

public sealed class TestOptionsTests
{
    /// <summary>
    /// Twenty-one configurations of its own, each with a memory cache no other has, so the twenty-first is past
    /// EF's limit on every machine and in every order, and not only where CI's order happened to put one.
    /// </summary>
    [Fact]
    public void A_context_built_after_the_twentieth_service_provider_is_no_error()
    {
        for (var built = 0; built < 21; built++)
        {
            using var cache = new MemoryCache(new MemoryCacheOptions());
            using var db    = new DbContext(TestOptions.For().UseSqlite("DataSource=:memory:").UseMemoryCache(cache).Options);

            db.Model.ShouldNotBeNull();
        }
    }
}
