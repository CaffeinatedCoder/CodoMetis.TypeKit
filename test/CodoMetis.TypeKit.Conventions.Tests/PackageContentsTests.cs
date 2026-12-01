namespace CodoMetis.TypeKit.Conventions.Tests;

/// <summary>
/// A package holds only the assemblies this repository builds, unless it brings a
/// <c>THIRD-PARTY-NOTICES.txt</c> (design/adr/0125, its rule 2): a bundled third-party assembly is
/// redistributed, and its license asks for its notice and text to travel with it.
/// </summary>
/// <remarks>
/// <para>
/// Read from the packages the packaging tests already pack from the current sources, so this packs nothing
/// of its own. An assembly is this repository's when a project file under <c>src/</c> has its name, so a new
/// package, or a project nested in one as the code fixes are, needs no edit here. Measured 2026-12-01 on
/// <c>release/2.4.0</c>: the seven packages hold ten assemblies, eight under <c>lib/</c> and the analyzer and
/// its code fixes under <c>analyzers/dotnet/cs</c>, each named after one of the eight project files.
/// </para>
/// <para>
/// What it cannot see: an assembly merged into one of ours keeps our name, and source copied into
/// <c>src/</c> compiles into it. Those stay with the review (CONTRIBUTING, "Licenses and third-party code").
/// </para>
/// </remarks>
[Collection(PacksCollection.Name)]
public sealed class PackageContentsTests(AnalyzerPackagingTests.Packs packs)
{
    private const string Notices = "THIRD-PARTY-NOTICES.txt";

    /// <summary>Managed assemblies, executables and native libraries: what a package can bundle as a binary.</summary>
    private static readonly string[] BinaryExtensions = [".dll", ".exe", ".so", ".dylib"];

    public static TheoryData<string> ShippingPackages => [.. Repository.ShippingProjects()];

    /// <summary>The floor: with no assembly found in a package, the rule below would hold it to nothing.</summary>
    [Theory]
    [MemberData(nameof(ShippingPackages))]
    public void The_package_holds_an_assembly_this_repository_builds(string package) =>
        Binaries(package).Where(IsBuiltHere).ShouldNotBeEmpty(
            $"{package} packs no assembly named after a project under src/. It packs: {string.Join(", ", packs.Entries(package))}.");

    [Theory]
    [MemberData(nameof(ShippingPackages))]
    public void A_package_with_a_third_party_assembly_brings_its_notices(string package)
    {
        var foreign = Binaries(package).Where(entry => !IsBuiltHere(entry)).ToList();
        if (foreign.Count == 0) return;

        var remedy =
            $"{package} packs {string.Join(", ", foreign)}, which no project under src/ builds. A package that contains third-party code " +
            $"carries a {Notices} at its root, with the license text of each entry (design/adr/0125, CONTRIBUTING's \"Licenses and " +
            "third-party code\"). Stop packing it, or pack the notices beside it.";

        packs.Entries(package).Contains(Notices, StringComparer.Ordinal).ShouldBeTrue(remedy);
        packs.Text(package, Notices).ShouldNotBeNullOrWhiteSpace($"{package}'s {Notices} is empty. {remedy}");
    }

    private IEnumerable<string> Binaries(string package) =>
        packs.Entries(package).Where(entry => BinaryExtensions.Contains(Path.GetExtension(entry), StringComparer.OrdinalIgnoreCase));

    /// <summary>By the project files under <c>src/</c>: an assembly is named after its project, here as in every SDK-style project.</summary>
    private static bool IsBuiltHere(string entry) =>
        Repository.ShippingProjectFiles().Select(Path.GetFileNameWithoutExtension)
                  .Contains(Path.GetFileNameWithoutExtension(entry), StringComparer.Ordinal);
}
