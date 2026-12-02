using System.Text.Json;

namespace CodoMetis.TypeKit.CiLanes.Tests;

/// <summary>
/// The gate's verdict on a run, from the <c>toJSON(needs)</c> the CI job writes. Each failing case starts from a
/// run that passes and breaks one thing: a failed selection, a cancelled leg, an answer the selection does not
/// write, a selected job that was skipped, and a skipped job that ran (#71, design/adr/0113).
/// </summary>
public sealed class GateTests : IDisposable
{
    private const string LinuxOnly = """["ubuntu-latest"]""";
    private const string LinuxAndWindows = """["ubuntu-latest","windows-latest"]""";
    private const string EveryLeg = """["ubuntu-latest","windows-latest","macos-latest"]""";

    /// <summary>The matrix the sandbox's checkout gives these answers: it has no shard, so each leg is one job.</summary>
    private const string Unsharded = "the matrix of a checkout without shards";

    private const string Analyzers = "test/CodoMetis.TypeKit.Analyzers.Tests/CodoMetis.TypeKit.Analyzers.Tests.csproj";
    private const string Conventions = "test/CodoMetis.TypeKit.Conventions.Tests/CodoMetis.TypeKit.Conventions.Tests.csproj";
    private const string Hygiene = "tools/PrHygiene/PrHygiene.csproj";

    private readonly ToolSandbox _tool = new("CiLanes", "ci-lanes");

    public void Dispose() => _tool.Dispose();

    private sealed record Run(
        string Changes = "success",
        string? Legs = LinuxOnly,
        string? Pack = "false",
        string? Suite = "prose",
        string? Projects = "[]",
        string? Matrix = Unsharded,
        string Test = "success",
        string PackJob = "skipped",
        string Consumer = "skipped",
        string SdkAlone = "skipped");

    private static readonly Run Prose = new();

    private static readonly Run Package = new(Pack: "true", Suite: "full", PackJob: "success", Consumer: "success", SdkAlone: "success");

    private static readonly Run Full = Package with { Legs = EveryLeg };

    private const string ReachedProjects = """["test/CodoMetis.TypeKit.Conventions.Tests/CodoMetis.TypeKit.Conventions.Tests.csproj","tools/PrHygiene/PrHygiene.csproj"]""";

    private static readonly Run Reach = Prose with { Legs = LinuxAndWindows, Suite = "reach", Projects = ReachedProjects };

    private (int Code, string Output) Judge(Run run, Action<Dictionary<string, object>>? edit = null)
    {
        var outputs = new Dictionary<string, string>();
        if (run.Legs is not null) outputs["legs"] = run.Legs;
        if (run.Pack is not null) outputs["pack"] = run.Pack;
        if (run.Suite is not null) outputs["suite"] = run.Suite;
        if (run.Projects is not null) outputs["projects"] = run.Projects;
        if (run.Matrix == Unsharded && run.Legs is not null && TryRunners(run.Legs) is { } runners)
        {
            var (shard, solution, projects) = run.Suite switch
            {
                "prose" => ("prose", "test/Prose.slnf", "[]"),
                "reach" => ("reach", "test/Reach.slnf", run.Projects ?? "[]"),
                _ => ("all", "CodoMetis.TypeKit.slnx", "[]"),
            };
            outputs["matrix"] = $"[{string.Join(',', runners.Select(os => Row(os, shard, solution, projects)))}]";
        }
        else if (run.Matrix is not null && run.Matrix != Unsharded) outputs["matrix"] = run.Matrix;

        var needs = new Dictionary<string, object>
        {
            ["changes"] = new { result = run.Changes, outputs },
            ["test"] = new { result = run.Test, outputs = new { } },
            ["pack"] = new { result = run.PackJob, outputs = new { } },
            ["consumer"] = new { result = run.Consumer, outputs = new { } },
            ["sdk-alone"] = new { result = run.SdkAlone, outputs = new { } },
        };
        edit?.Invoke(needs);

        var file = Path.Combine(_tool.Work, $"{Guid.NewGuid():N}.json");
        File.WriteAllText(file, JsonSerializer.Serialize(needs));
        var (code, output, _) = _tool.Run(arguments: ["gate", file]);
        return (code, output);
    }

    private static string Row(string os, string shard, string solution, string projects = "[]") =>
        $$"""{"os":"{{os}}","shard":"{{shard}}","solution":"{{solution}}","projects":{{projects}}}""";

    private static string List(params string[] projects) => JsonSerializer.Serialize(projects);

    private static string[]? TryRunners(string legs)
    {
        try { return JsonSerializer.Deserialize<string[]>(legs); }
        catch (JsonException) { return null; }
    }

    /// <summary>The sandbox's checkout as one with two shards: the analyzer tests alone, and the conventions with a tool.</summary>
    private void Shards()
    {
        File.WriteAllText(Path.Combine(_tool.Repo, "CodoMetis.TypeKit.slnx"),
            $"""<Solution><Project Path="src/CodoMetis.TypeKit/CodoMetis.TypeKit.csproj" /><Project Path="{Analyzers}" /><Project Path="{Conventions}" /><Project Path="{Hygiene}" /></Solution>""");
        Directory.CreateDirectory(Path.Combine(_tool.Repo, "test", "shards"));
        foreach (var (name, projects) in new (string, string[])[] { ("analyzers", [Analyzers]), ("rest", [Conventions, Hygiene]) })
            File.WriteAllText(Path.Combine(_tool.Repo, "test", "shards", $"{name}.slnf"), JsonSerializer.Serialize(new { solution = new { path = "../../CodoMetis.TypeKit.slnx", projects } }));
    }

    private static string Sharded(params string[] runners) =>
        $"[{string.Join(',', runners.SelectMany(os => new[] { Row(os, "analyzers", "test/shards/analyzers.slnf"), Row(os, "rest", "test/shards/rest.slnf") }))}]";

    private void Passes(Run run)
    {
        var (code, output) = Judge(run);
        code.ShouldBe(0, output);
        output.ShouldNotContain("::error::");
    }

    private void Fails(Run run, string problem, Action<Dictionary<string, object>>? edit = null)
    {
        var (code, output) = Judge(run, edit);
        code.ShouldBe(1, output);
        output.ShouldContain($"::error::{problem}");
    }

    [Fact]
    public void A_prose_run_passes_with_the_pack_skipped() => Passes(Prose);

    [Fact]
    public void A_package_run_passes_with_the_pack_run() => Passes(Package);

    [Fact]
    public void An_analyzer_run_passes_with_Windows_and_the_pack() => Passes(Package with { Legs = LinuxAndWindows });

    [Fact]
    public void A_test_run_passes_with_Windows_and_no_pack() => Passes(Prose with { Legs = LinuxAndWindows, Suite = "full" });

    [Theory]
    [InlineData("Prose")]
    [InlineData("all")]
    [InlineData("")]
    public void A_suite_answer_the_selection_does_not_write_fails(string suite) =>
        Fails(Prose with { Suite = suite }, $"The changes job's suite output is '{suite}'");

    [Fact]
    public void The_prose_suite_beside_another_leg_fails() =>
        Fails(Prose with { Legs = LinuxAndWindows }, "The changes job chose the prose suite for a run with more than the Linux leg");

    [Fact]
    public void The_prose_suite_beside_the_pack_fails() =>
        Fails(Package with { Suite = "prose" }, "The changes job chose the prose suite for a run with more than the Linux leg");

    [Fact]
    public void A_run_that_is_not_selected_passes_with_every_leg() => Passes(Full);

    [Fact]
    public void A_reached_suite_passes_on_Linux_and_Windows() => Passes(Reach);

    [Fact]
    public void A_reached_suite_passes_on_Linux_alone() => Passes(Reach with { Legs = LinuxOnly });

    /// <summary>The narrowed suite is held like any other: a leg that was skipped or cancelled fails the run (#268).</summary>
    [Theory]
    [InlineData("cancelled")]
    [InlineData("skipped")]
    [InlineData("failure")]
    public void A_reached_suite_whose_legs_did_not_succeed_fails(string result) =>
        Fails(Reach with { Test = result }, $"The job 'test' was selected and ended '{result}'.");

    [Fact]
    public void A_reached_suite_beside_the_pack_fails() =>
        Fails(Reach with { Pack = "true", PackJob = "success", Consumer = "success", SdkAlone = "success" }, "The changes job chose the reached suite for a run with the pack or the macOS leg");

    [Fact]
    public void A_reached_suite_beside_every_leg_fails() =>
        Fails(Reach with { Legs = EveryLeg }, "The changes job chose the reached suite for a run with the pack or the macOS leg");

    /// <summary>An empty filter would build and test nothing, and pass.</summary>
    [Theory]
    [InlineData("[]")]
    [InlineData("""["CodoMetis.TypeKit.slnx"]""")]
    [InlineData("""["src/CodoMetis.TypeKit/CodoMetis.TypeKit.csproj"]""")]
    [InlineData("""["test/../src/CodoMetis.TypeKit/CodoMetis.TypeKit.csproj"]""")]
    [InlineData("""["test/A.Tests/A.Tests.csproj","test/A.Tests/A.Tests.csproj"]""")]
    public void A_reached_suite_without_its_projects_fails(string projects) =>
        Fails(Reach with { Projects = projects }, "The changes job chose the reached suite with the projects");

    [Theory]
    [InlineData("full")]
    [InlineData("prose")]
    public void Projects_beside_a_suite_that_has_its_own_fail(string suite) =>
        Fails((suite == "full" ? Package : Prose) with { Projects = ReachedProjects }, $"The changes job named projects for the {suite} suite");

    [Theory]
    [InlineData("test/A.Tests/A.Tests.csproj")]
    [InlineData("""{"projects":[]}""")]
    [InlineData("""[1]""")]
    public void A_projects_answer_the_selection_does_not_write_fails(string projects) =>
        Fails(Reach with { Projects = projects }, "The changes job's projects output is");

    [Fact]
    public void A_missing_projects_answer_fails() => Fails(Prose with { Projects = null }, "The changes job's projects output is missing");

    [Theory]
    [InlineData("failure")]
    [InlineData("cancelled")]
    [InlineData("skipped")]
    public void A_selection_that_did_not_succeed_fails(string result) =>
        Fails(Prose with { Changes = result, Legs = null, Pack = null, Suite = null, Projects = null }, $"The changes job ended '{result}'");

    [Theory]
    [InlineData("cancelled")]
    [InlineData("failure")]
    [InlineData("skipped")]
    public void A_test_matrix_that_did_not_succeed_fails(string result) =>
        Fails(Package with { Test = result }, $"The job 'test' was selected and ended '{result}'.");

    [Fact]
    public void A_selected_pack_that_was_skipped_fails() =>
        Fails(Package with { PackJob = "skipped" }, "The job 'pack' was selected and ended 'skipped'.");

    [Fact]
    public void A_cancelled_consumer_fails() =>
        Fails(Package with { Consumer = "cancelled" }, "The job 'consumer' was selected and ended 'cancelled'.");

    [Fact]
    public void An_unselected_job_that_ran_fails() =>
        Fails(Prose with { Consumer = "success" }, "The job 'consumer' was not selected and ended 'success', not skipped");

    /// <summary>The smoke test where the SDK is alone is a job of the pack lane (decision 135): judged with it, in both directions.</summary>
    [Theory]
    [InlineData("failure")]
    [InlineData("cancelled")]
    [InlineData("skipped")]
    public void A_selected_run_where_the_SDK_is_alone_that_did_not_succeed_fails(string result) =>
        Fails(Package with { SdkAlone = result }, $"The job 'sdk-alone' was selected and ended '{result}'.");

    [Fact]
    public void An_unselected_run_where_the_SDK_is_alone_that_ran_fails() =>
        Fails(Prose with { SdkAlone = "success" }, "The job 'sdk-alone' was not selected and ended 'success', not skipped");

    [Theory]
    [InlineData("True")]
    [InlineData("yes")]
    [InlineData("")]
    public void A_pack_answer_the_selection_does_not_write_fails(string pack) =>
        Fails(Prose with { Pack = pack }, $"The changes job's pack output is '{pack}'");

    [Fact]
    public void A_missing_answer_fails() => Fails(Prose with { Pack = null }, "The changes job's pack output is missing");

    [Theory]
    [InlineData("""["ubuntu-latest","macos-latest"]""")]
    [InlineData("""["windows-latest","ubuntu-latest"]""")]
    [InlineData("""["ubuntu"]""")]
    [InlineData("ubuntu-latest")]
    [InlineData("[]")]
    public void A_matrix_the_selection_does_not_write_fails(string legs) =>
        Fails(Prose with { Legs = legs }, "The changes job's legs output is");

    /// <summary>
    /// The test jobs are the matrix (design/adr/0150), and a matrix job reports one result for all its rows: a shard
    /// the matrix leaves out is a job that never ran, beside jobs that all passed. So the matrix is held to the one
    /// the tool writes from the checkout for the same answers.
    /// </summary>
    [Fact]
    public void A_run_with_every_shard_on_every_leg_passes()
    {
        Shards();

        Passes(Full with { Matrix = Sharded("ubuntu-latest", "windows-latest", "macos-latest") });
        Passes(Package with { Matrix = Sharded("ubuntu-latest") });
    }

    [Fact]
    public void A_matrix_without_one_of_its_shards_fails()
    {
        Shards();

        Fails(Package with { Matrix = $"[{Row("ubuntu-latest", "analyzers", "test/shards/analyzers.slnf")}]" }, "The changes job's matrix output is");
    }

    [Fact]
    public void A_matrix_without_a_shard_on_one_leg_fails()
    {
        Shards();

        Fails(Package with { Legs = LinuxAndWindows, Matrix = $"[{Row("ubuntu-latest", "analyzers", "test/shards/analyzers.slnf")},{Row("ubuntu-latest", "rest", "test/shards/rest.slnf")},{Row("windows-latest", "rest", "test/shards/rest.slnf")}]" },
            "The changes job's matrix output is");
    }

    /// <summary>One job a leg is what a checkout without usable shards gets, and no other.</summary>
    [Fact]
    public void A_matrix_that_ignores_the_shards_fails()
    {
        Shards();

        Fails(Package, "The changes job's matrix output is");
    }

    [Fact]
    public void A_matrix_whose_shard_tests_another_solution_fails()
    {
        Shards();

        Fails(Package with { Matrix = Sharded("ubuntu-latest").Replace("test/shards/analyzers.slnf", "test/shards/rest.slnf") }, "The changes job's matrix output is");
    }

    [Theory]
    [InlineData("[]")]
    [InlineData("""{"include":[]}""")]
    [InlineData("ubuntu-latest")]
    [InlineData("")]
    public void A_matrix_answer_the_selection_does_not_write_fails(string matrix) =>
        Fails(Prose with { Matrix = matrix }, $"The changes job's matrix output is '{matrix}'");

    [Fact]
    public void A_missing_matrix_fails() => Fails(Prose with { Matrix = null }, "The changes job's matrix output is missing");

    [Fact]
    public void A_prose_run_whose_job_tests_the_whole_solution_fails() =>
        Fails(Prose with { Matrix = $"[{Row("ubuntu-latest", "all", "CodoMetis.TypeKit.slnx")}]" }, "The changes job's matrix output is");

    /// <summary>A reached suite's rows hold its projects between them, each in its shard's job.</summary>
    [Fact]
    public void A_reached_suite_passes_with_each_project_in_its_shards_job()
    {
        Shards();

        Passes(Reach with
        {
            Legs = LinuxOnly, Projects = List(Analyzers, Conventions, Hygiene),
            Matrix = $"[{Row("ubuntu-latest", "analyzers", "test/Reach.slnf", List(Analyzers))},{Row("ubuntu-latest", "rest", "test/Reach.slnf", List(Conventions, Hygiene))}]",
        });
    }

    [Fact]
    public void A_reached_suite_whose_jobs_leave_a_project_out_fails()
    {
        Shards();

        Fails(Reach with
        {
            Legs = LinuxOnly, Projects = List(Analyzers, Conventions, Hygiene),
            Matrix = $"[{Row("ubuntu-latest", "analyzers", "test/Reach.slnf", List(Analyzers))},{Row("ubuntu-latest", "rest", "test/Reach.slnf", List(Conventions))}]",
        }, "The changes job's matrix output is");
    }

    /// <summary>A shard that was cancelled, skipped or failed ends the matrix job that way, whatever its other shards did.</summary>
    [Theory]
    [InlineData("cancelled")]
    [InlineData("skipped")]
    [InlineData("failure")]
    public void A_sharded_run_whose_test_jobs_did_not_all_succeed_fails(string result)
    {
        Shards();

        Fails(Package with { Matrix = Sharded("ubuntu-latest"), Test = result }, $"The job 'test' was selected and ended '{result}'.");
    }

    [Fact]
    public void A_job_the_gate_does_not_know_fails() =>
        Fails(Prose, "The gate does not know the job 'docs'", needs => needs["docs"] = new { result = "success", outputs = new { } });

    [Fact]
    public void A_job_the_gate_does_not_need_fails() =>
        Fails(Prose, "The gate does not need the job 'consumer'", needs => needs.Remove("consumer"));

    [Fact]
    public void The_summary_tables_each_job()
    {
        var file = Path.Combine(_tool.Work, "needs.json");
        File.WriteAllText(file, JsonSerializer.Serialize(new Dictionary<string, object>
        {
            ["changes"] = new { result = "success", outputs = new { legs = LinuxOnly, pack = "false", suite = "prose", projects = "[]", matrix = $"[{Row("ubuntu-latest", "prose", "test/Prose.slnf")}]" } },
            ["test"] = new { result = "success" },
            ["pack"] = new { result = "skipped" },
            ["consumer"] = new { result = "skipped" },
            ["sdk-alone"] = new { result = "skipped" },
        }));
        var summary = Path.Combine(_tool.Work, "summary.md");

        _tool.Run(arguments: ["gate", file, "--summary", summary]).Code.ShouldBe(0);

        File.ReadAllText(summary).ShouldContain("| pack | no | skipped |");
    }
}
