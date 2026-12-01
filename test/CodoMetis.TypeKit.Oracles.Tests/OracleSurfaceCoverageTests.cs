namespace CodoMetis.TypeKit.Oracles.Tests;

/// <summary>
/// Every public member of the shipping libraries is named by a claim's surfaces or waived with a reason, so the API
/// cannot grow without deciding which oracle holds it (design/adr/0112).
/// </summary>
/// <remarks>
/// <para>
/// <see cref="ApiSurface"/> enumerates the members, <c>test/oracles/claims.json</c> says which a claim covers, and
/// <c>test/oracles/surface-waivers.json</c> says which need no oracle and why. A waiver that no longer matches an
/// unclaimed member is stale and fails too, so the list shrinks as the claims grow.
/// </para>
/// <para>
/// The members are those of every target a library has, not of the one asset this process loads (issue 330): until
/// 2026-12-01 a member that only a <c>net11.0</c> asset has was asked for nothing here, and a claim that named it
/// failed as naming a member that does not exist. The assemblies of the other targets are read as metadata, by a
/// reader written for that, so two tests hold the reading itself: it finds assets and members beside the loaded
/// ones, and on the loaded ones it lists what reflection lists.
/// </para>
/// </remarks>
public sealed class OracleSurfaceCoverageTests
{
    /// <summary>A floor against the enumeration going quiet. 336 on 2026-12-01.</summary>
    private const int KnownMembers = 300;

    /// <summary>
    /// Floors against the other targets going quiet, which the loaded assets would hide: on 2026-12-01 the ASP.NET
    /// Core, EF Core and Testing packages have a <c>net11.0</c> asset, of 38, 12 and 10 members.
    /// </summary>
    private const int KnownAssetsOfAnotherTarget = 3, KnownMembersOfAnotherTarget = 50;

    [Fact]
    public void The_surface_is_enumerated()
    {
        ApiSurface.Members.Count.ShouldBeGreaterThanOrEqualTo(KnownMembers);
        ApiSurface.Members.ShouldContain("Result.CatchAsync");
        ApiSurface.Members.ShouldContain("Option.Some");
        ApiSurface.Members.ShouldContain("FaultResponse.WithType");
    }

    /// <summary>
    /// The surface is more than this process loads. Without the assets of the other targets every other test here
    /// passes on the loaded ones alone, and a member of another target is asked for nothing again.
    /// </summary>
    [Fact]
    public void The_surface_is_read_on_the_targets_this_process_does_not_load()
    {
        var loaded = ApiSurface.Loaded.Select(assembly => (assembly.GetName().Name, ApiSurface.TargetOf(assembly))).ToHashSet();
        var beside = ApiSurface.Assets.Where(asset => !loaded.Contains((asset.Library, asset.Target))).ToList();

        beside.Count.ShouldBeGreaterThanOrEqualTo(KnownAssetsOfAnotherTarget,
            "The build handed over too few assemblies of a target this process does not load (ReferenceEveryTargetOfTheSurface, in the project file).");
        beside.Where(asset => asset.Members.Count == 0).Select(asset => $"{asset.Library} on {asset.Target}")
              .ShouldBeEmpty("An assembly of another target was read and no public member found in it.");
        beside.Sum(asset => asset.Members.Count).ShouldBeGreaterThanOrEqualTo(KnownMembersOfAnotherTarget);

        // One member of each kind: on one target only (design/adr/0141), and on both.
        ApiSurface.TargetsOf("UnionAssertions.ShouldBeCase").ShouldBe(["net11.0"]);
        ApiSurface.TargetsOf("ResultAssertions.ShouldBeError").ShouldBe(["net10.0", "net11.0"]);
        ApiSurface.Describe("UnionAssertions.ShouldBeCase").ShouldBe("UnionAssertions.ShouldBeCase (net11.0 only)");
        ApiSurface.Describe("ResultAssertions.ShouldBeError").ShouldBe("ResultAssertions.ShouldBeError");
    }

    /// <summary>
    /// The metadata reader against a second answer: for each library this process loads, the assembly the build
    /// handed over for that target lists what reflection lists in the loaded one, kind for kind (constructors,
    /// operators, fields, properties, nested types, the members of an extension block).
    /// </summary>
    [Fact]
    public void An_assembly_read_as_metadata_lists_what_reflection_lists()
    {
        ApiSurface.Loaded.Count.ShouldBeGreaterThanOrEqualTo(5);
        ApiSurface.Assets.Select(asset => asset.Library).Distinct(StringComparer.Ordinal)
                  .ShouldBe(ApiSurface.Loaded.Select(assembly => assembly.GetName().Name!).Order(StringComparer.Ordinal),
                            "The libraries the build handed over are not the libraries this process loads.");

        foreach (var assembly in ApiSurface.Loaded)
        {
            var (library, target) = (assembly.GetName().Name!, ApiSurface.TargetOf(assembly));
            var asset = ApiSurface.Assets.SingleOrDefault(asset => asset.Library == library && asset.Target == target);
            var reflected = ApiSurface.Reflected(assembly);

            asset.ShouldNotBeNull($"The build handed over no assembly of {library} for {target}, the target this process loads it for.");
            reflected.ShouldNotBeEmpty($"Reflection finds no public member in {library}.");
            asset.Members.ShouldBe(reflected, $"{library} on {target}: read as metadata from '{asset.Path}', and by reflection from '{assembly.Location}'.");
        }
    }

    [Fact]
    public void Every_public_member_is_claimed_or_waived()
    {
        var claimed = Claimed();
        var waived = OracleCatalogue.SurfaceWaivers.Keys.SelectMany(ApiSurface.Matching).ToHashSet(StringComparer.Ordinal);

        ApiSurface.Members.Where(member => !claimed.Contains(member) && !waived.Contains(member)).Select(ApiSurface.Describe)
                  .ShouldBeEmpty("These public members are named by no claim and no waiver. Either a document promises something about "
                               + "them, and the claim goes into test/oracles/claims.json, or they need no oracle, and test/oracles/surface-waivers.json says why. "
                               + "A member that one target alone has is held like any other, and its key is written without the target.");
    }

    [Fact]
    public void No_waiver_is_stale()
    {
        var claimed = Claimed();
        var stale = new List<string>();

        foreach (var (glob, reason) in OracleCatalogue.SurfaceWaivers)
        {
            var members = ApiSurface.Matching(glob);
            if (members.Count == 0)
                stale.Add($"'{glob}' matches no public member");
            else if (members.All(claimed.Contains))
                stale.Add($"'{glob}' matches only members a claim already covers ({members.Count}): remove the waiver");
            if (reason.Trim().Length < 10)
                stale.Add($"'{glob}' needs a reason");
        }

        stale.ShouldBeEmpty("Waivers to clean up.");
    }

    private static HashSet<string> Claimed() =>
        OracleCatalogue.Claims.SelectMany(claim => claim.Surfaces).Distinct().SelectMany(ApiSurface.Matching).ToHashSet(StringComparer.Ordinal);
}
