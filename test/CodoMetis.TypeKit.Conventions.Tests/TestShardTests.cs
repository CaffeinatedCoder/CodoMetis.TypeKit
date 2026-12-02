using System.Text.Json;
using System.Xml.Linq;

namespace CodoMetis.TypeKit.Conventions.Tests;

/// <summary>
/// A test leg of CI runs the whole suite as one job per shard, each a solution filter under <c>test/shards/</c>
/// (design/adr/0150). So every project of the solution outside <c>src/</c> is in exactly one of them: a test project in
/// none would be built and run by no job, with every job green, and one in two would run twice.
/// </summary>
/// <remarks>
/// Read from the solution and the filters themselves, not from <c>tools/CiLanes</c>, which makes the same check before
/// it writes the matrix and falls back to one job a leg when it fails. That fallback keeps the tests and loses the
/// time, silently, so the last test here holds the tool to the filters: the matrix it writes for this checkout is one
/// job per leg and shard. The shipping projects are in no shard; each is built by the test projects that reference it.
/// </remarks>
public sealed class TestShardTests
{
    private const string Folder = "test/shards";
    private const string Solution = "CodoMetis.TypeKit.slnx";
    private const string Conventions = "test/CodoMetis.TypeKit.Conventions.Tests/CodoMetis.TypeKit.Conventions.Tests.csproj";

    private static string[] Runners => ["ubuntu-latest", "windows-latest", "macos-latest"];

    private static IReadOnlyList<string> SolutionProjects() =>
    [
        .. XDocument.Load(Path.Combine(Repository.Root, Solution)).Descendants("Project")
                    .Select(project => ((string)project.Attribute("Path")!).Replace('\\', '/'))
                    .Where(project => !project.StartsWith("src/", StringComparison.Ordinal))
    ];

    private static IReadOnlyList<(string Name, string SolutionPath, string[] Projects)> Shards() =>
    [
        .. Directory.GetFiles(Path.Combine(Repository.Root, Folder), "*.slnf").Order(StringComparer.Ordinal).Select(file =>
        {
            using var filter = JsonDocument.Parse(File.ReadAllText(file));
            var solution = filter.RootElement.GetProperty("solution");
            return (Path.GetFileNameWithoutExtension(file), solution.GetProperty("path").GetString()!,
                    solution.GetProperty("projects").EnumerateArray().Select(project => project.GetString()!.Replace('\\', '/')).ToArray());
        })
    ];

    private static IReadOnlyList<string> ProseProjects()
    {
        using var filter = JsonDocument.Parse(File.ReadAllText(Path.Combine(Repository.Root, "test", "Prose.slnf")));
        return [.. filter.RootElement.GetProperty("solution").GetProperty("projects").EnumerateArray().Select(project => project.GetString()!.Replace('\\', '/'))];
    }

    [Fact]
    public void Every_project_outside_src_is_in_exactly_one_shard()
    {
        var shards = Shards();
        var projects = SolutionProjects();

        projects.ShouldContain(Conventions, $"{Solution} was read without the conventions tests, so the reading is broken.");
        shards.Count.ShouldBeGreaterThan(1, $"{Folder} holds one filter or none, so a leg is one job again (decision 150).");

        var homes = projects.ToDictionary(project => project, project => shards.Where(shard => shard.Projects.Contains(project, StringComparer.Ordinal)).Select(shard => shard.Name).ToList());

        homes.Where(home => home.Value.Count == 0).Select(home => home.Key).ShouldBeEmpty(
            $"These projects of {Solution} are in no filter of {Folder}, so no test job builds or runs them, and every job passes. " +
            "Add each to one shard, by its measured time (decision 150).");
        homes.Where(home => home.Value.Count > 1).Select(home => $"{home.Key} ({string.Join(", ", home.Value)})").ShouldBeEmpty(
            $"These projects are in more than one filter of {Folder}, so their tests run twice a leg.");
    }

    [Fact]
    public void A_shard_is_a_filter_of_the_solution_holding_projects_of_it()
    {
        var projects = SolutionProjects();

        foreach (var (name, solution, held) in Shards())
        {
            name.ShouldMatch("^[a-z0-9]+(?:-[a-z0-9]+)*$", $"{Folder}/{name}.slnf: a shard's name is in its job's name and its artifact's, lower-case letters, digits and hyphens.");
            solution.ShouldBe($"../../{Solution}", $"{Folder}/{name}.slnf does not filter the solution.");
            held.ShouldNotBeEmpty($"{Folder}/{name}.slnf holds no project, so its job builds and tests nothing, and passes.");
            held.Where(project => !projects.Contains(project, StringComparer.Ordinal)).ShouldBeEmpty(
                $"{Folder}/{name}.slnf names projects {Solution} does not hold outside src/. A shipping project is built by the tests that reference it.");
            held.ShouldBe([.. held.Order(StringComparer.Ordinal)], customMessage: $"{Folder}/{name}.slnf does not list its projects in ordinal order.");
        }
    }

    /// <summary>
    /// The conventions read what the prose suite builds beside them, the woven probes among it (decision 113), so the
    /// shard that runs them builds all of it. A reached suite keeps them together for the same reason.
    /// </summary>
    [Fact]
    public void The_shard_of_the_conventions_holds_the_prose_suite()
    {
        var home = Shards().Single(shard => shard.Projects.Contains(Conventions, StringComparer.Ordinal));

        ProseProjects().Where(project => !home.Projects.Contains(project, StringComparer.Ordinal)).ShouldBeEmpty(
            $"{Folder}/{home.Name}.slnf runs the conventions without these projects of test/Prose.slnf, which a prose-only change builds beside them.");
    }

    /// <summary>
    /// ci-lanes writes one job per leg and shard for this checkout. Were it to refuse the filters, each leg would run
    /// the whole solution as one job: every test still run, and the run slow again with nothing to say so.
    /// </summary>
    [Fact]
    public void The_selection_writes_one_test_job_per_leg_and_shard()
    {
        var (code, text) = CiLaneTests.Run(CiLaneTests.CiLanes, ["select", "--event", "workflow_dispatch", "--ref", "refs/heads/main"]);
        code.ShouldBe(0, text);

        var matrix = text.Split('\n').SingleOrDefault(line => line.StartsWith("matrix=", StringComparison.Ordinal));
        matrix.ShouldNotBeNull($"ci-lanes select wrote no matrix answer: {text}");
        using var rows = JsonDocument.Parse(matrix["matrix=".Length..]);

        rows.RootElement.EnumerateArray()
            .Select(row => $"{row.GetProperty("os").GetString()} {row.GetProperty("shard").GetString()} {row.GetProperty("solution").GetString()}")
            .ShouldBe(Runners.SelectMany(runner => Shards().Select(shard => $"{runner} {shard.Name} {Folder}/{shard.Name}.slnf")),
                $"ci-lanes does not run the shards of {Folder} on every leg of a full run: {text}");
    }
}
