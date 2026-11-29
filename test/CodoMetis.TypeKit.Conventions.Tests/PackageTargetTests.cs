using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace CodoMetis.TypeKit.Conventions.Tests;

/// <summary>
/// A package has a target beside <c>net10.0</c> when its code or its dependencies differ there, and the tests of
/// every package run on every target a consumer can have (design/adr/0136).
/// </summary>
/// <remarks>
/// <para>
/// Measured 2026-11-29 on SDK 11.0.100: the base, Generators, Serilog and Testing packages built for
/// <c>net11.0</c> from the same sources are the assemblies their <c>net10.0</c> builds are, with the same member
/// references and method bodies. A second asset of such a package is a copy a consumer gains nothing from, so a
/// second target needs a reason this test can find: a source that compiles differently there
/// (<c>NET11_0_OR_GREATER</c>), or a package reference whose central version that target raises. The reverse
/// holds too: a source under such a symbol in a package without the target is compiled for no asset.
/// </para>
/// <para>
/// A package without a <c>net11.0</c> asset is still what a <c>net11.0</c> application runs, on the .NET 11
/// runtime, where the frameworks under it answer differently: on the day of the measurement a dictionary keyed by
/// an <c>Option</c> was refused in System.Text.Json's words there (issue 298), and no test saw it, because the
/// four suites ran on <c>net10.0</c> alone. So a package's test project has every target any package has.
/// </para>
/// <para>
/// Read from MSBuild's evaluation, since <c>Directory.Build.props</c> sets the single target and a project file
/// clears it. Nothing here names a package: the projects are those of <c>src/</c>, and the targets are theirs.
/// </para>
/// </remarks>
public sealed partial class PackageTargetTests
{
    /// <summary>The target every run-time package has (decision 44); another one is the one that needs a reason.</summary>
    private const string Floor = "net10.0";

    private static readonly ConcurrentDictionary<string, Task<Project>> Evaluated = new(StringComparer.Ordinal);

    public static TheoryData<string> ShippingPackages => [.. Repository.ShippingProjects()];

    [Theory]
    [MemberData(nameof(ShippingPackages))]
    public async Task A_target_beside_the_floor_has_code_or_a_dependency_of_its_own(string package)
    {
        var project = await Shipping(package);
        if (!project.RunsInAnApplication) return;

        project.Targets.ShouldContain(Floor, $"{package} has no {Floor} asset, which every run-time package has (design/adr/0044).");

        var sources = Directory.EnumerateFiles(Path.Combine(Repository.Root, "src", package), "*.cs", SearchOption.AllDirectories)
                               .Where(path => !InBuildOutput(path))
                               .ToDictionary(path => Path.GetRelativePath(Repository.Root, path), File.ReadAllText, StringComparer.Ordinal);

        foreach (var target in project.Targets.Where(target => target != Floor))
        {
            var conditional = sources.Where(source => source.Value.Contains(Symbol(target), StringComparison.Ordinal)).Select(source => source.Key).ToList();
            var raised = project.PackageReferences.Intersect(RaisedOn(target), StringComparer.OrdinalIgnoreCase).ToList();

            (conditional.Count > 0 || raised.Count > 0).ShouldBeTrue(
                $"{package} has a {target} target, and nothing of it differs there: no source under {Symbol(target)}, and no package " +
                $"reference whose version Directory.Packages.props raises for {target}. Its {target} assembly would be a copy of the " +
                $"{Floor} one, which a {target} application already gets. A target is added with the first code or dependency that " +
                "needs it, as a release decision (design/adr/0136).");
        }

        var orphaned = sources.SelectMany(source => TargetSymbol().Matches(source.Value).Select(match => (File: source.Key, Target: $"net{match.Groups["major"].Value}.0")))
                              .Where(use => Major(use.Target) > Major(Floor) && !project.Targets.Contains(use.Target, StringComparer.Ordinal))
                              .Select(use => $"{use.File}: {Symbol(use.Target)}")
                              .Distinct(StringComparer.Ordinal)
                              .ToList();

        orphaned.ShouldBeEmpty(
            $"{package} has code for a target it does not build, so no asset holds it. Give the package that target, with its tests, its " +
            "package validation and its smoke consumer (design/adr/0136), or remove the code.");
    }

    [Theory]
    [MemberData(nameof(ShippingPackages))]
    public async Task The_tests_of_a_package_run_on_every_target_a_package_has(string package)
    {
        if (!(await Shipping(package)).RunsInAnApplication) return;

        var everyTarget = await EveryTarget();
        var tests = Path.Combine(Repository.Root, "test", $"{package}.Tests", $"{package}.Tests.csproj");

        File.Exists(tests).ShouldBeTrue($"{package} has no test project at test/{package}.Tests, so nothing runs it on any target.");

        var missing = everyTarget.Except((await Evaluate(tests)).Targets, StringComparer.Ordinal).ToList();

        missing.ShouldBeEmpty(
            $"test/{package}.Tests does not run on {string.Join(" and ", missing)}. An application on that target runs {package}, on its own " +
            "asset or on the one below, and what the frameworks under it do there is seen by a test run there and by nothing else " +
            "(design/adr/0136). Give the test project every target: <TargetFramework></TargetFramework> and " +
            $"<TargetFrameworks>{string.Join(';', everyTarget)}</TargetFrameworks>.");
    }

    /// <summary>
    /// The positive controls: the projects are found and evaluated, both kinds of package exist, so each branch above
    /// judges something, and the compiler's own package is left out by its target and not by its name.
    /// </summary>
    [Fact]
    public async Task The_shipping_projects_and_their_targets_are_read()
    {
        var projects = new List<Project>();
        foreach (var package in Repository.ShippingProjects()) projects.Add(await Shipping(package));

        projects.Count(project => project.RunsInAnApplication).ShouldBeGreaterThanOrEqualTo(6);
        projects.Count(project => !project.RunsInAnApplication).ShouldBeGreaterThanOrEqualTo(1, "No shipping project targets netstandard, so the analyzers are judged as a run-time package.");
        projects.Count(project => project.RunsInAnApplication && project.Targets.Count > 1).ShouldBeGreaterThanOrEqualTo(2, "No package has a second target, so no reason for one is checked.");
        projects.Count(project => project.RunsInAnApplication && project.Targets.Count == 1).ShouldBeGreaterThanOrEqualTo(1, "Every package has a second target, so the test projects of a package without one are held by nothing.");

        (await EveryTarget()).Count.ShouldBeGreaterThanOrEqualTo(2);
        RaisedOn("net11.0").ShouldContain("Microsoft.EntityFrameworkCore.Relational", "Directory.Packages.props' net11.0 group is not read, so no raised dependency counts as a reason.");
        Symbol("net11.0").ShouldBe("NET11_0_OR_GREATER");
    }

    private static Task<Project> Shipping(string package) => Evaluate(Path.Combine(Repository.Root, "src", package, $"{package}.csproj"));

    /// <summary>Every target a run-time package has, in order: what an application that installs them can be built for.</summary>
    private static async Task<IReadOnlyList<string>> EveryTarget()
    {
        var targets = new SortedSet<string>(Comparer<string>.Create((left, right) => Major(left).CompareTo(Major(right))));
        foreach (var package in Repository.ShippingProjects())
        {
            var project = await Shipping(package);
            if (project.RunsInAnApplication) targets.UnionWith(project.Targets);
        }
        return [.. targets];
    }

    /// <summary>The packages whose central version <c>Directory.Packages.props</c> raises for one target.</summary>
    private static IReadOnlyList<string> RaisedOn(string target) =>
    [
        .. XDocument.Load(Path.Combine(Repository.Root, "Directory.Packages.props")).Descendants("ItemGroup")
                    .Where(group => group.Attribute("Condition")?.Value.Replace(" ", "", StringComparison.Ordinal) == $"'$(TargetFramework)'=='{target}'")
                    .Elements("PackageVersion")
                    .Select(version => version.Attribute("Update")?.Value)
                    .OfType<string>(),
    ];

    private static string Symbol(string target) => $"{target.ToUpperInvariant().Replace('.', '_')}_OR_GREATER";

    private static int Major(string target) => int.Parse(TargetName().Match(target).Groups["major"].Value, System.Globalization.CultureInfo.InvariantCulture);

    private static bool InBuildOutput(string path)
    {
        var segments = Path.GetRelativePath(Repository.Root, path).Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        return segments.Contains("bin", StringComparer.Ordinal) || segments.Contains("obj", StringComparer.Ordinal);
    }

    private static Task<Project> Evaluate(string project) => Evaluated.GetOrAdd(project, static async path =>
    {
        using var process = Process.Start(new ProcessStartInfo(
            "dotnet", ["msbuild", path, "-getProperty:TargetFramework", "-getProperty:TargetFrameworks", "-getItem:PackageReference", "-nodeReuse:false"])
        {
            RedirectStandardOutput = true,
            RedirectStandardError  = true,
        })!;

        var output = process.StandardOutput.ReadToEndAsync();
        var errors = process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();

        process.ExitCode.ShouldBe(0, $"dotnet msbuild {path} failed:{Environment.NewLine}{await output}{await errors}");

        using var document = JsonDocument.Parse(await output);
        var properties = document.RootElement.GetProperty("Properties");
        var targets = $"{properties.GetProperty("TargetFrameworks").GetString()};{properties.GetProperty("TargetFramework").GetString()}"
                      .Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                      .Distinct(StringComparer.Ordinal)
                      .ToList();
        var references = document.RootElement.GetProperty("Items").TryGetProperty("PackageReference", out var items)
            ? items.EnumerateArray().Select(item => item.GetProperty("Identity").GetString()).OfType<string>().ToList()
            : [];

        targets.ShouldNotBeEmpty($"{path} evaluates to no target framework.");

        return new Project(targets, references);
    });

    /// <summary>A project's targets and the packages it references, as MSBuild evaluates them.</summary>
    private sealed record Project(IReadOnlyList<string> Targets, IReadOnlyList<string> PackageReferences)
    {
        /// <summary>False for a project the compiler loads, an analyzer: it has no asset an application runs.</summary>
        public bool RunsInAnApplication => Targets.All(target => TargetName().IsMatch(target));
    }

    [GeneratedRegex(@"^net(?<major>\d+)\.0$")]
    private static partial Regex TargetName();

    [GeneratedRegex(@"\bNET(?<major>\d+)_0_OR_GREATER\b")]
    private static partial Regex TargetSymbol();
}
