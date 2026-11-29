using System.Diagnostics;
using System.Text.Json;
using System.Xml.Linq;

namespace CodoMetis.TypeKit.Conventions.Tests;

/// <summary>
/// Every package the release publishes went through package validation at pack, for each of its targets
/// (design/adr/0134): the release builds nothing itself, so the pack of CI's Pack job is the only place the public
/// surface is compared.
/// </summary>
/// <remarks>
/// Package validation makes two comparisons at pack. Against the baseline, the last stable release on nuget.org, per
/// target the baseline has. And inside the package, each target against the one below it: measured 2026-11-29 on SDK
/// 11.0.100, a member that <c>lib/net10.0</c> has and <c>lib/net11.0</c> lacks fails the pack with CP0002, under
/// <c>--no-build</c> as the Pack job packs. So <c>net11.0</c> is held to <c>net10.0</c>, and <c>net10.0</c> to the
/// baseline, as long as validation is on for the project and it has the baseline: a project that turned validation
/// off, or dropped the baseline, would publish a surface nothing compared, and its pack would pass. A target whose
/// assembly the pack leaves out is the pack's own to refuse (NU5128, an error here, measured the same day).
/// Read from MSBuild's evaluation of each project, not from its file: <c>Directory.Build.props</c> sets both
/// properties, and a project file or an import can unset either.
/// </remarks>
public sealed class PackageValidationTests
{
    public static TheoryData<string> ShippingPackages => [.. Repository.ShippingProjects()];

    private static string Baseline =>
        XDocument.Load(Path.Combine(Repository.Root, "Directory.Build.props")).Descendants("PackageValidationBaselineVersion").Single().Value.Trim();

    [Theory]
    [MemberData(nameof(ShippingPackages))]
    public async Task The_package_is_validated_at_pack_against_the_baseline(string package)
    {
        var properties = await Evaluate(package);

        properties["EnablePackageValidation"].ShouldBe("true",
            $"{package} packs with package validation off, so nothing compares its public surface with the last release or between its targets.");

        var baseline = properties["PackageValidationBaselineVersion"];
        if (baseline == Baseline) return;

        // A package the baseline version did not have yet has no baseline until the next release, and says so by a
        // condition that names that version, as the Serilog and Testing packages did at 1.0.0: once the baseline moves
        // on, the condition no longer holds and the package is compared like the others.
        var condition = $"'$(PackageValidationBaselineVersion)' == '{Baseline}'";
        var declared = File.ReadAllText(Path.Combine(Repository.Root, "src", package, $"{package}.csproj")).Contains(condition, StringComparison.Ordinal);

        (baseline.Length == 0 && declared).ShouldBeTrue(
            $"{package} is validated against '{baseline}', not against {Baseline}, the last stable release. A package {Baseline} did not have yet " +
            $"clears the property under Condition=\"{condition}\"; nothing else changes it.");
    }

    /// <summary>The positive controls: the projects are found, the properties read, and a package with two targets is among them.</summary>
    [Fact]
    public async Task The_shipping_projects_are_evaluated()
    {
        Repository.ShippingProjects().Count.ShouldBeGreaterThanOrEqualTo(7);

        var satellite = await Evaluate("CodoMetis.TypeKit.EntityFrameworkCore");

        satellite["TargetFrameworks"].Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Length
                                     .ShouldBeGreaterThanOrEqualTo(2, "The EF Core package no longer has two targets, so the comparison between targets is held for no package the test knows.");
        Baseline.ShouldMatch(@"^\d+\.\d+\.\d+$", "Directory.Build.props' PackageValidationBaselineVersion is not a stable version (design/adr/0134).");
    }

    private static async Task<IReadOnlyDictionary<string, string>> Evaluate(string package)
    {
        var names = new[] { "EnablePackageValidation", "PackageValidationBaselineVersion", "TargetFrameworks" };
        var project = Path.Combine(Repository.Root, "src", package, $"{package}.csproj");

        using var process = Process.Start(new ProcessStartInfo("dotnet", ["msbuild", project, .. names.Select(name => $"-getProperty:{name}"), "-nodeReuse:false"])
        {
            RedirectStandardOutput = true,
            RedirectStandardError  = true,
        })!;

        var output = process.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken);
        var errors = process.StandardError.ReadToEndAsync(TestContext.Current.CancellationToken);
        await process.WaitForExitAsync(TestContext.Current.CancellationToken);

        process.ExitCode.ShouldBe(0, $"dotnet msbuild {package} failed:{Environment.NewLine}{await output}{await errors}");

        using var document = JsonDocument.Parse(await output);
        var evaluated = document.RootElement.GetProperty("Properties");

        return names.ToDictionary(name => name, name => evaluated.GetProperty(name).GetString()?.Trim() ?? "", StringComparer.Ordinal);
    }
}
