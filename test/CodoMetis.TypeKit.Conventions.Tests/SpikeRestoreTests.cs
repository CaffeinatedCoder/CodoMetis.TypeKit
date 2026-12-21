using System.Diagnostics;
using System.Xml.Linq;

namespace CodoMetis.TypeKit.Conventions.Tests;

/// <summary>
/// Every project of the repository restores on a machine that holds nothing but the repository. GitHub's dependency
/// submission restores whichever projects its <c>find</c> lists first, spikes included, and fails the pull request
/// at the first that does not (issue 418). The two ways a spike stopped restoring are refused here, from the files:
/// a restore would need the network, and a package already in the machine's cache hides a source that does not exist.
/// </summary>
public sealed class SpikeRestoreTests
{
    private static readonly Lazy<IReadOnlyList<string>> Tracked = new(TrackedFiles);

    private static readonly IReadOnlyList<string> Configs =
        [.. Tracked.Value.Where(path => Path.GetFileName(path).Equals("nuget.config", StringComparison.OrdinalIgnoreCase))];

    private static readonly IReadOnlyList<string> SpikeProjects =
        [.. Tracked.Value.Where(path => path.StartsWith("spikes/", StringComparison.Ordinal) && path.EndsWith(".csproj", StringComparison.Ordinal))];

    [Fact]
    public void A_nuget_config_names_only_sources_every_machine_has()
    {
        Configs.ShouldNotBeEmpty("No tracked nuget.config to hold the check to.");

        var local = Configs.SelectMany(path => Load(path).Descendants("packageSources").Elements("add")
                                                         .Select(source => source.Attribute("value")?.Value ?? "")
                                                         .Where(value => !value.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                                                         .Select(value => $"{path}: {value}"));

        local.ShouldBeEmpty(
            "A folder or an environment variable as a package source fails the restore (NU1301) on a machine without it. " +
            "Name nuget.org in the file, and let the spike's script add its feed with -p:RestoreAdditionalProjectSources.");
    }

    [Fact]
    public void A_spike_that_builds_the_generators_from_source_pins_no_Metalama()
    {
        SpikeProjects.Count(BuildsTheGenerators).ShouldBeGreaterThan(0, "No spike references src/CodoMetis.TypeKit.Generators, so the check sees nothing.");

        var pinned = SpikeProjects.Where(BuildsTheGenerators)
                                  .SelectMany(path => Load(path).Descendants("PackageReference")
                                                                .Select(package => package.Attribute("Include")?.Value ?? "")
                                                                .Where(id => id.StartsWith("Metalama.", StringComparison.OrdinalIgnoreCase))
                                                                .Select(id => $"{path}: {id}"));

        pinned.ShouldBeEmpty(
            "src/ moves to each new Metalama, and an older pin beside it fails the restore (NU1605). Reference the published " +
            "CodoMetis.TypeKit.Generators the spike measured instead of the project.");
    }

    private static bool BuildsTheGenerators(string path) =>
        Load(path).Descendants("ProjectReference")
                  .Any(reference => (reference.Attribute("Include")?.Value ?? "").Replace('\\', '/')
                                                                                 .EndsWith("src/CodoMetis.TypeKit.Generators/CodoMetis.TypeKit.Generators.csproj", StringComparison.Ordinal));

    private static XDocument Load(string path) => XDocument.Load(Path.Combine(Repository.Root, path));

    private static IReadOnlyList<string> TrackedFiles()
    {
        using var process = Process.Start(new ProcessStartInfo("git", ["-C", Repository.Root, "ls-files", "-z"])
        {
            RedirectStandardOutput = true,
            RedirectStandardError  = true,
        })!;

        var errors = process.StandardError.ReadToEndAsync();
        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();

        process.ExitCode.ShouldBe(0, $"git ls-files failed: {errors.Result}");

        return output.Split('\0', StringSplitOptions.RemoveEmptyEntries);
    }
}
