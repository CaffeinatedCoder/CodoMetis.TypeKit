using System.Text.RegularExpressions;

namespace CodoMetis.TypeKit.Conventions.Tests;

/// <summary>
/// The parts of the release path that fail silently, or on release day, rather than on a PR.
/// </summary>
/// <remarks>
/// Trusted Publishing matches on the workflow's <em>file name</em>, the environment and the
/// repository, none of which the build sees: rename one and the next tag fails with an
/// authentication error that says nothing about the rename. The SBOM has the opposite shape: a
/// build-only reference added later would silently widen it into a document that contradicts the
/// nuspec. The workflows are matched by YAML structure (a key at its indentation), never by a phrase
/// that a comment explaining the rule could also contain.
/// </remarks>
public sealed partial class ReleaseWiringTests
{
    /// <summary>The workflow file name the nuget.org trusted-publishing policy names.</summary>
    private const string ReleaseWorkflowFileName = "release.yml";

    /// <summary>The environment the policy expects, and the approval gate.</summary>
    private const string PublishEnvironment = "nuget";

    /// <summary>The smoke test, a tool project (design/adr/0092), and the dll the workflows run.</summary>
    private const string SmokeTestProject = "tools/ConsumerSmokeTest/ConsumerSmokeTest.csproj";
    private const string SmokeTest = "dotnet tools/ConsumerSmokeTest/bin/Release/net10.0/consumer-smoke-test.dll";

    /// <summary>The release's own checks, a tool project (design/adr/0134), and the dll release.yml runs.</summary>
    private const string ReleaseCheck = "dotnet tools/ReleaseCheck/bin/Release/net10.0/release-check.dll";

    /// <summary>The condition every cache step of the build workflow carries: off in the run whose packages are published.</summary>
    private const string NotPublishing = "${{ !inputs.publishing }}";

    private static string ReleaseWorkflow => Workflow(ReleaseWorkflowFileName);

    private static string BuildWorkflow => Workflow("dotnet.yml");

    [Fact]
    public void The_release_workflow_has_the_file_name_the_policy_names() =>
        File.Exists(Path.Combine(Repository.Root, ".github", "workflows", ReleaseWorkflowFileName))
            .ShouldBeTrue($"No .github/workflows/{ReleaseWorkflowFileName}. The trusted-publishing policy names the workflow by file name, " +
                          "so renaming it stops publishing with an authentication error that does not mention the rename.");

    [Fact]
    public void The_publish_job_is_gated_on_the_environment_the_policy_expects() =>
        Job(ReleaseWorkflow, "publish").ShouldMatch($@"(?m)^\s+environment:\s*{PublishEnvironment}\s*$",
            $"The publish job is not gated on the '{PublishEnvironment}' environment. The OIDC token carries it as a claim, and it is the approval gate.");

    /// <summary>
    /// The split exists so that nothing running unattended can mint a publishing token, and no job can both publish and
    /// write to the repository: only <c>publish</c> mints, only <c>release</c> writes, and the jobs that check
    /// (<c>preflight</c>, <c>verify</c>) and the build workflow they frame (<c>ci</c>) do neither.
    /// </summary>
    [Fact]
    public void Only_the_publish_job_may_mint_a_token()
    {
        var jobs = Jobs(ReleaseWorkflow);

        jobs.Keys.ShouldBe(["preflight", "ci", "verify", "publish", "release"], ignoreOrder: true,
            "The release workflow no longer has the preflight/ci/verify/publish/release split these tests assume.");

        foreach (var (name, job) in jobs)
        {
            var mintsToken = IdTokenWrite().IsMatch(job);

            mintsToken.ShouldBe(name == "publish",
                name == "publish" ? "The publish job does not request id-token: write, so OIDC login cannot work." : $"The {name} job may mint an OIDC token.");
            ContentsWrite().IsMatch(job).ShouldBe(name == "release",
                name == "release" ? "The release job cannot create the GitHub release without contents: write." : $"The {name} job may write to the repository.");
        }

        Regex.IsMatch(ReleaseWorkflow[..ReleaseWorkflow.IndexOf("\njobs:", StringComparison.Ordinal)], @"(?m)^permissions:\s*\n  contents: read\s*\n(?!  )")
             .ShouldBeTrue("release.yml's workflow-level permissions are no longer contents: read alone, so a job that names none gets more.");
    }

    /// <summary>
    /// A re-run of the publish job is the answer to a partial failure, so it must complete what is
    /// missing. Measured 2026-09-28 with the SDK's own push against a stand-in feed: a .nupkg the feed
    /// already has is skipped together with its .snupkg, so symbols pushed alongside their package
    /// are never retried, and the re-run goes green without them. The symbol packages are pushed in a
    /// step of their own; with <c>--no-symbols</c>, or without a symbol source NuGet can resolve,
    /// that push skips every .snupkg without an error.
    /// </summary>
    [Fact]
    public void A_re_run_of_the_publish_job_completes_missing_symbols()
    {
        var pushes = Steps(Job(ReleaseWorkflow, "publish")).Where(step => step.Contains("dotnet nuget push", StringComparison.Ordinal)).ToList();

        pushes.Count.ShouldBeGreaterThanOrEqualTo(2, "The publish job no longer pushes the packages and the symbol packages in steps of their own.");
        pushes.Where(step => !step.Contains("--skip-duplicate", StringComparison.Ordinal)).ShouldBeEmpty(
            "A push without --skip-duplicate fails a re-run on the first package nuget.org already has.");

        var symbols = pushes.Where(step => SymbolPackageGlob().IsMatch(step)).ToList();

        symbols.Count.ShouldBe(1,
            "No step of the publish job pushes the .snupkg files on their own. NuGet skips a .snupkg together with a duplicate .nupkg, " +
            "so a re-run would go green with a failed symbol upload still missing.");
        symbols[0].ShouldNotContain("--no-symbols", Case.Sensitive, "The symbol push passes --no-symbols, so NuGet skips every .snupkg without an error.");
        symbols[0].ShouldContain("--symbol-source", Case.Sensitive,
            "The symbol push names no --symbol-source, so a .snupkg NuGet resolves no symbol endpoint for is skipped without an error.");
    }

    /// <summary>
    /// The preflight job hands tools/ReleaseCheck the Version property as MSBuild evaluates it, the ref and the
    /// changelog, and <c>ci</c> waits for it: a tag that is not <c>v&lt;Version&gt;</c> fails in under a minute, before
    /// the lanes start. What the check refuses is held by its own tests (<c>PreflightTests</c>); this holds that the
    /// workflow asks it, with nothing that could skip the question.
    /// </summary>
    [Fact]
    public void The_release_checks_the_tag_and_the_changelog_before_CI_starts()
    {
        var preflight = Job(ReleaseWorkflow, "preflight");
        var steps = Steps(preflight).ToList();

        preflight.ShouldNotMatch(JobKey("if", ".*"), "release.yml:preflight carries a job-level condition, so a release can skip its tag and changelog check.");
        preflight.ShouldNotMatch(JobKey("needs", ".*"), "release.yml:preflight waits for another job, so a mistyped tag no longer fails first.");

        var resolve = steps.SingleOrDefault(step => Regex.IsMatch(step, @"(?m)^\s+id:\s*version\s*$"));
        resolve.ShouldNotBeNull("release.yml:preflight has no step with id version.");
        resolve.ShouldContain("dotnet msbuild src/CodoMetis.TypeKit/CodoMetis.TypeKit.csproj -getProperty:Version", Case.Sensitive,
            "release.yml:preflight does not evaluate the Version property with MSBuild, so the tag is checked against something other than what the packages carry.");

        var check = steps.SingleOrDefault(step => step.Contains($"{ReleaseCheck} preflight", StringComparison.Ordinal));
        check.ShouldNotBeNull("release.yml:preflight does not run release-check preflight, so it would publish whatever was typed.");
        check.ShouldNotMatch(@"(?m)^\s+if:", "release.yml:preflight's check carries a condition.");
        check.ShouldMatch(@"(?m)^\s+id:\s*check\s*$", "release.yml:preflight's check is not the step with id check, whose outputs the job hands on.");
        check.ShouldContain("VERSION: ${{ steps.version.outputs.version }}", Case.Sensitive, "The check is not given the version the step before it evaluated.");

        // The publish job's own condition: the run that publishes is the run held to a dated heading.
        var publishes = Regex.Match(Job(ReleaseWorkflow, "publish"), @"(?m)^    if:\s*\$\{\{\s*(?<condition>.+?)\s*\}\}\s*$").Groups["condition"].Value;
        publishes.ShouldBe("github.event_name == 'push' || !inputs.dry_run", "release.yml:publish no longer runs on a tag's push or a dispatch with the dry run off.");
        check.ShouldContain($"PUBLISHING: ${{{{ {publishes} }}}}", Case.Sensitive,
            "The check's PUBLISHING is not the publish job's condition, so a run that publishes is not the run held to a dated changelog heading.");

        foreach (var argument in new[] { @"--version ""$VERSION""", @"--ref ""$GITHUB_REF""", @"--publishing ""$PUBLISHING""", "--changelog CHANGELOG.md", @"--output ""$GITHUB_OUTPUT""" })
            check.ShouldContain(argument, Case.Sensitive, $"release.yml:preflight does not pass {argument} to the check.");

        preflight.ShouldMatch(@"(?m)^\s+run:\s*dotnet build tools/ReleaseCheck -c Release\s*$", "release.yml:preflight runs the check without building it in Release first.");
        preflight.IndexOf("dotnet build tools/ReleaseCheck", StringComparison.Ordinal).ShouldBeLessThan(preflight.IndexOf($"{ReleaseCheck} preflight", StringComparison.Ordinal),
            "release.yml:preflight builds the check after running it.");

        foreach (var output in new[] { "version", "prerelease" })
            preflight.ShouldMatch($@"(?m)^      {output}:\s*\$\{{\{{ steps\.check\.outputs\.{output} \}}\}}\s*$",
                $"release.yml:preflight has no `{output}` output taken from the check's, so the jobs after it have nothing to read.");

        Job(ReleaseWorkflow, "ci").ShouldMatch(JobKey("needs", @"(?:preflight|\[\s*preflight\s*\])"),
            "release.yml:ci does not need preflight, so every lane runs before a mistyped tag fails.");
    }

    [Fact]
    public void The_build_workflow_runs_the_consumer_smoke_test_in_both_modes()
    {
        File.Exists(Path.Combine(Repository.Root, SmokeTestProject)).ShouldBeTrue($"{SmokeTestProject} does not exist.");

        Job(BuildWorkflow, "pack").ShouldMatch($@"(?m)^\s+run:\s*{Regex.Escape(SmokeTest)} dist\s*$",
            "dotnet.yml:pack does not run the smoke test against its packed feed, so the release publishes packages nothing installed.");
        Job(BuildWorkflow, "consumer").ShouldMatch($@"(?m)^\s+run:\s*{Regex.Escape(SmokeTest)}\s*$",
            "dotnet.yml:consumer does not run the smoke test in its other mode, packing its own feed.");
    }

    /// <summary>
    /// The smoke test publishes a consumer with Native AOT, which needs clang and zlib: every job that
    /// runs it installs them first. Its <c>--sdk-alone</c> run publishes nothing (decision 135).
    /// </summary>
    [Fact]
    public void Every_job_that_runs_the_smoke_test_installs_the_Native_AOT_prerequisites_first()
    {
        var jobs = new[] { ("release.yml", ReleaseWorkflow), ("dotnet.yml", BuildWorkflow) }
                   .SelectMany(workflow => Jobs(workflow.Item2).Select(job => (Name: $"{workflow.Item1}:{job.Key}", Text: job.Value)))
                   .Where(job => SmokeTestStep().IsMatch(job.Text) && !SdkAloneStep().IsMatch(job.Text))
                   .ToList();

        jobs.Select(job => job.Name).ShouldBe(["dotnet.yml:pack", "dotnet.yml:consumer"], ignoreOrder: true, "the build workflow's pack and consumer jobs, and no job of the release");

        foreach (var (name, text) in jobs)
        {
            var install = AotPrerequisites().Match(text);

            install.Success.ShouldBeTrue($"{name} runs the smoke test without installing clang and zlib1g-dev.");
            install.Index.ShouldBeLessThan(SmokeTestStep().Match(text).Index, $"{name} installs the Native AOT prerequisites after the smoke test.");
        }
    }

    /// <summary>
    /// The workflows run the smoke test's built dll from bin/Release, so every job that runs it builds it in
    /// Release first: the solution's build, or the tool's own. Without one, the step fails on a dll that is
    /// not there, or runs one a cache left behind.
    /// </summary>
    [Fact]
    public void Every_job_that_runs_the_smoke_test_builds_it_first()
    {
        var jobs = new[] { ("release.yml", ReleaseWorkflow), ("dotnet.yml", BuildWorkflow) }
                   .SelectMany(workflow => Jobs(workflow.Item2).Select(job => (Name: $"{workflow.Item1}:{job.Key}", Text: job.Value)))
                   .Where(job => SmokeTestStep().IsMatch(job.Text))
                   .ToList();

        jobs.Select(job => job.Name).ShouldBe(["dotnet.yml:pack", "dotnet.yml:consumer", "dotnet.yml:sdk-alone"], ignoreOrder: true,
            "the build workflow's pack, consumer and sdk-alone jobs, and no job of the release");

        foreach (var (name, text) in jobs)
        {
            var build = SmokeTestBuild().Match(text);

            build.Success.ShouldBeTrue($"{name} runs the smoke test without building it in Release: build the solution or {SmokeTestProject} with -c Release first.");
            build.Index.ShouldBeLessThan(SmokeTestStep().Match(text).Index, $"{name} builds the smoke test after running it.");
        }
    }

    /// <summary>
    /// The changes job asks tools/CiLanes which lanes the run needs (design/adr/0113), and hands its two answers to the
    /// jobs that read them: the test matrix and the pack lane. Before decision 113 the job decided in a shell `case`
    /// whose list missed inputs and failed open (#70). The checkout is the whole history, since the diff is against
    /// the base branch or the commit a push replaced.
    /// </summary>
    [Fact]
    public void The_changes_job_selects_the_lanes_with_ci_lanes()
    {
        var changes = Job(BuildWorkflow, "changes");

        foreach (var output in new[] { "legs", "pack", "suite", "projects", "matrix" })
            changes.ShouldMatch($@"(?m)^      {output}:\s*\$\{{\{{ steps\.select\.outputs\.{output} \}}\}}\s*$",
                $"dotnet.yml:changes has no `{output}` output taken from the select step's, so the jobs it selects have nothing to read.");

        var select = Steps(changes).SingleOrDefault(step => Regex.IsMatch(step, @"(?m)^\s+id:\s*select\s*$"));
        select.ShouldNotBeNull("dotnet.yml:changes has no step with id select.");
        select.ShouldContain("dotnet tools/CiLanes/bin/Release/net10.0/ci-lanes.dll select", Case.Sensitive, "dotnet.yml:changes does not run the selection's built dll.");
        foreach (var argument in new[] { @"--event ""$GITHUB_EVENT_NAME""", @"--ref ""$GITHUB_REF""", @"--base ""$BASE_REF""", @"--before ""$BEFORE""", @"--output ""$GITHUB_OUTPUT""" })
            select.ShouldContain(argument, Case.Sensitive, $"dotnet.yml:changes does not pass {argument} to the selection.");
        select.ShouldContain("BASE_REF: ${{ github.base_ref }}", Case.Sensitive);
        select.ShouldContain("BEFORE: ${{ github.event.before }}", Case.Sensitive);

        changes.ShouldMatch(@"(?m)^\s+run:\s*dotnet build tools/CiLanes -c Release\s*$", "dotnet.yml:changes runs the selection without building it in Release first.");
        changes.ShouldMatch(@"(?m)^\s+fetch-depth:\s*0\s*$", "dotnet.yml:changes checks out a shallow clone, which has neither the base branch nor the commit a push replaced.");
    }

    /// <summary>
    /// The test jobs are the matrix the selection writes, one per leg and shard (design/adr/0150), and nothing else
    /// decides which run: the release calls this workflow, so its run has every shard on every leg because the
    /// selection gives a run that is not selected all of them (SelectionTests), and the gate holds the matrix to that.
    /// A condition on the job, or a matrix cut short on its first failure, would take a shard out past both.
    /// </summary>
    [Fact]
    public void The_test_matrix_is_the_selection()
    {
        var test = Job(BuildWorkflow, "test");

        test.ShouldMatch(JobKey("needs", @"(?:changes|\[\s*changes\s*\])"), "dotnet.yml:test does not need changes, so it cannot read the selected legs.");
        test.ShouldMatch(@"(?m)^      matrix:\s*\n        include:\s*\$\{\{ fromJSON\(needs\.changes\.outputs\.matrix\) \}\}\s*$",
            "dotnet.yml:test's matrix is not the changes job's matrix alone, so the selection no longer decides which legs and shards run.");
        test.ShouldMatch(JobKey("runs-on", Regex.Escape("${{ matrix.os }}")), "dotnet.yml:test does not run on its row's runner.");
        test.ShouldMatch(@"(?m)^      fail-fast:\s*false\s*$", "dotnet.yml:test cancels its other shards when one fails, so a run reports one failure of several.");
        test.ShouldNotMatch(JobKey("if", ".*"), "dotnet.yml:test carries a condition, so a shard the selection chose can be skipped: the matrix alone decides.");
        test.ShouldMatch(@"(?m)^\s+name:\s*test-results-\$\{\{ matrix\.os \}\}-\$\{\{ matrix\.shard \}\}\s*$",
            "dotnet.yml:test does not name its results after its runner and its shard, so two shards upload under one name and the second fails.");

        // A row names what it restores, builds and tests: a shard's filter, test/Prose.slnf, or test/Reach.slnf
        // (decision 127); a row that names nothing, the whole solution.
        test.ShouldMatch(@"(?m)^      SOLUTION:\s*\$\{\{ matrix\.solution \|\| 'CodoMetis\.TypeKit\.slnx' \}\}\s*$",
            "dotnet.yml:test does not take its solution from its row of the matrix, falling back to the whole solution.");

        // The reached suite is written from the changes job's projects before anything restores it.
        var write = Steps(test).SingleOrDefault(step => step.Contains("> test/Reach.slnf", StringComparison.Ordinal));
        write.ShouldNotBeNull("dotnet.yml:test does not write test/Reach.slnf, so a reached suite builds a filter nobody wrote.");
        write.ShouldMatch(@"(?m)^\s+if:\s*needs\.changes\.outputs\.suite == 'reach'\s*$", "dotnet.yml:test writes test/Reach.slnf for a run that is not a reached suite.");
        write.ShouldContain("PROJECTS: ${{ toJSON(matrix.projects) }}", Case.Sensitive, "dotnet.yml:test does not write test/Reach.slnf from its row's projects, the reached projects of its shard.");
        write.ShouldContain("""printf '{"solution":{"path":"../CodoMetis.TypeKit.slnx","projects":%s}}\n' "$PROJECTS" > test/Reach.slnf""", Case.Sensitive,
            "dotnet.yml:test does not write test/Reach.slnf as a filter of the solution holding the changes job's projects.");
        test.IndexOf("> test/Reach.slnf", StringComparison.Ordinal).ShouldBeLessThan(test.IndexOf(@"dotnet restore ""$SOLUTION""", StringComparison.Ordinal),
            "dotnet.yml:test restores before it writes test/Reach.slnf.");
        foreach (var command in new[] { @"dotnet restore ""$SOLUTION""", @"dotnet build ""$SOLUTION"" -c Release", @"dotnet test --solution ""$SOLUTION"" -c Release" })
            test.ShouldContain(command, Case.Sensitive, $"dotnet.yml:test does not run `{command}`, so the suite the changes job chose is not what it builds or tests.");
    }

    /// <summary>Pack, Consumer and the smoke test where the SDK is alone start beside the test legs (#117) and run when the pack lane is selected.</summary>
    [Fact]
    public void Pack_and_Consumer_run_when_the_pack_lane_is_selected()
    {
        foreach (var name in new[] { "pack", "consumer", "sdk-alone" })
        {
            var job = Job(BuildWorkflow, name);

            job.ShouldMatch(JobKey("needs", @"\[\s*changes\s*\]"),
                $"dotnet.yml:{name} does not need [ changes ] alone: it reads the selection, and waits for nothing else.");
            job.ShouldMatch(JobKey("if", Regex.Escape("needs.changes.outputs.pack == 'true'")),
                $"dotnet.yml:{name} is not conditioned on `needs.changes.outputs.pack == 'true'`, so it runs on every pull request again or never.");
        }
    }

    /// <summary>
    /// One job builds the consumers where the pinned SDK is the only one in its .NET installation (decision 135, #281).
    /// A hosted runner's default installation holds several SDKs, so the job names a directory of its own before
    /// setup-dotnet reads it, installs nothing else, and runs the smoke test's <c>--sdk-alone</c>, which refuses any
    /// other installation. Without the flag the job is a second Consumer job, and passes.
    /// </summary>
    [Fact]
    public void One_job_runs_the_smoke_test_where_the_pinned_SDK_is_alone()
    {
        var alone = Jobs(BuildWorkflow).Where(job => SdkAloneStep().IsMatch(job.Value)).ToList();
        alone.Select(job => job.Key).ShouldBe(["sdk-alone"], "dotnet.yml runs the smoke test's --sdk-alone in no job, or in another than sdk-alone.");

        var steps = Steps(alone[0].Value).ToList();
        var directory = steps.FindIndex(step => Regex.IsMatch(step, @"(?m)^\s+run:\s*echo ""DOTNET_INSTALL_DIR=\$RUNNER_TEMP/[A-Za-z0-9_-]+"" >> ""\$GITHUB_ENV""\s*$"));
        var setups = steps.Select((step, index) => (step, index)).Where(candidate => candidate.step.Contains("actions/setup-dotnet@", StringComparison.Ordinal)).ToList();

        directory.ShouldBeGreaterThanOrEqualTo(0,
            "dotnet.yml:sdk-alone names no DOTNET_INSTALL_DIR under $RUNNER_TEMP, so setup-dotnet installs beside the SDKs the runner's image has.");
        setups.Count.ShouldBe(1, "dotnet.yml:sdk-alone sets up .NET more than once, or never: a second SDK in the installation is what the job is there to leave out.");
        setups[0].index.ShouldBeGreaterThan(directory, "dotnet.yml:sdk-alone names its installation directory after setup-dotnet has installed.");
        setups[0].step.ShouldMatch(@"(?m)^\s+global-json-file:\s*global\.json\s*$", "dotnet.yml:sdk-alone does not install the SDK global.json pins.");
        setups[0].step.ShouldNotMatch(@"(?m)^\s+dotnet-version:", "dotnet.yml:sdk-alone installs a version typed in the workflow beside the pinned one.");
    }

    /// <summary>
    /// The CI job is the required build check: it judges every other job, so it needs each of them, and it runs under
    /// <c>always()</c>, since a skipped job reads as a passing required check (KB-043). A job added without joining its
    /// needs would go unjudged; the gate itself fails a job it does not know.
    /// </summary>
    [Fact]
    public void The_CI_job_judges_every_other_job()
    {
        var jobs = Jobs(BuildWorkflow);
        var ci = Job(BuildWorkflow, "ci");

        var needs = Regex.Match(ci, @"(?m)^    needs:\s*\[(?<jobs>[^\]]*)\]\s*$");
        needs.Success.ShouldBeTrue("dotnet.yml:ci has no `needs: [ ... ]` list.");
        needs.Groups["jobs"].Value.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
             .ShouldBe(jobs.Keys.Where(name => name != "ci"), ignoreOrder: true, "dotnet.yml:ci does not need exactly every other job, so it cannot judge them all.");

        ci.ShouldMatch(JobKey("if", Regex.Escape("always()")), "dotnet.yml:ci does not run under always(), so a failed or cancelled job skips it, and a skipped CI reads as passing.");
        ci.ShouldMatch(@"(?m)^\s+NEEDS:\s*\$\{\{ toJSON\(needs\) \}\}\s*$", "dotnet.yml:ci does not hand the gate toJSON(needs).");
        ci.ShouldContain("dotnet tools/CiLanes/bin/Release/net10.0/ci-lanes.dll gate", Case.Sensitive, "dotnet.yml:ci does not run the gate.");
        ci.ShouldMatch(@"(?m)^\s+name:\s*CI\s*$", "dotnet.yml:ci is not named CI, the required check's name.");
    }

    /// <summary>
    /// The release runs every lane of the build workflow before it verifies (#74): the Windows and macOS legs and the
    /// smoke test's own-feed mode, which a pull request may have skipped, and the Pack job, whose packages it
    /// publishes. <c>verify</c> waits for all of it, and <c>publish</c> for <c>verify</c>.
    /// </summary>
    [Fact]
    public void The_release_runs_the_build_workflow_before_it_verifies()
    {
        BuildWorkflow.ShouldMatch(@"(?m)^  workflow_call:\s*$", "dotnet.yml cannot be called: it has no workflow_call trigger.");
        Job(ReleaseWorkflow, "ci").ShouldMatch(JobKey("uses", Regex.Escape("./.github/workflows/dotnet.yml")), "release.yml:ci does not call dotnet.yml.");
        Needs(Job(ReleaseWorkflow, "verify")).ShouldContain("ci", "release.yml:verify does not need ci, so it reads the packages before the lanes have passed, or finds none.");
        Needs(Job(ReleaseWorkflow, "publish")).ShouldContain("verify", "release.yml:publish does not need verify, so it pushes packages nothing checked.");
        Needs(Job(ReleaseWorkflow, "release")).ShouldContain("publish", "release.yml:release does not need publish, so a GitHub release can name packages nuget.org never got.");

        foreach (var name in new[] { "verify", "publish", "release" })
            Needs(Job(ReleaseWorkflow, name)).ShouldContain("preflight", $"release.yml:{name} reads the version from preflight's outputs and does not need it, so it reads an empty one.");
    }

    /// <summary>
    /// The run whose packages are published restores from nuget.org and from no cache (#249): NuGet checks a package's
    /// signature as it extracts it, and a cache's contents skipped that check and can be written by any run on the
    /// default branch. <c>release.yml</c> says so with <c>publishing: true</c>, and every cache step of the build
    /// workflow is off under it. A <c>ref</c> check would miss a dispatch of the release from a branch.
    /// </summary>
    [Fact]
    public void The_run_whose_packages_are_published_restores_no_cache()
    {
        Regex.IsMatch(BuildWorkflow, @"(?m)^  workflow_call:\s*\n    inputs:\s*\n(?:      #.*\n)*      publishing:\s*\n(?:        .*\n)*?        type:\s*boolean\s*\n")
             .ShouldBeTrue("dotnet.yml's workflow_call has no boolean `publishing` input, so a caller cannot turn its caches off.");
        Regex.IsMatch(Job(ReleaseWorkflow, "ci"), @"(?m)^    with:\s*\n      publishing:\s*true\s*$")
             .ShouldBeTrue("release.yml:ci does not pass `publishing: true`, so the packages it publishes may be built from a cache.");

        CachedWhilePublishing(BuildWorkflow).ShouldBeEmpty(
            $"These steps of dotnet.yml restore or save a cache in the run whose packages are published. Give each `if: {NotPublishing}`.");
        CachedWhilePublishing(ReleaseWorkflow.Replace(NotPublishing, "", StringComparison.Ordinal)).ShouldBeEmpty(
            "release.yml caches. Every job of the release restores from nuget.org; `inputs.publishing` is the build workflow's, and says nothing here.");
    }

    /// <summary>The cache check itself, on steps of each shape: it must see a cache to refuse one, and dotnet.yml may hold none.</summary>
    [Theory]
    [InlineData("uses: actions/cache@0123456789abcdef0123456789abcdef01234567 # v5.0.0\n        with:\n          path: ~/.nuget/packages", true)]
    [InlineData("uses: actions/cache/restore@0123456789abcdef0123456789abcdef01234567 # v5.0.0\n        with:\n          path: ~/.nuget/packages", true)]
    [InlineData("uses: actions/cache/save@0123456789abcdef0123456789abcdef01234567 # v5.0.0", true)]
    [InlineData("uses: actions/setup-dotnet@0123456789abcdef0123456789abcdef01234567 # v5.4.0\n        with:\n          global-json-file: global.json\n          cache: true", true)]
    [InlineData("uses: actions/setup-dotnet@0123456789abcdef0123456789abcdef01234567 # v5.4.0\n        with:\n          cache-dependency-path: '**/packages.lock.json'", true)]
    [InlineData("uses: actions/cache@0123456789abcdef0123456789abcdef01234567 # v5.0.0\n        if: github.event_name == 'pull_request'", true)]
    [InlineData("uses: actions/cache@0123456789abcdef0123456789abcdef01234567 # v5.0.0\n        if: ${{ !inputs.publishing }}\n        with:\n          path: ~/.nuget/packages", false)]
    [InlineData("if: ${{ !inputs.publishing }}\n        uses: actions/cache/restore@0123456789abcdef0123456789abcdef01234567 # v5.0.0", false)]
    [InlineData("uses: actions/setup-dotnet@0123456789abcdef0123456789abcdef01234567 # v5.4.0\n        with:\n          global-json-file: global.json", false)]
    [InlineData("run: dotnet restore --no-cache\n        # a cache: of nothing", false)]
    public void A_cache_step_is_seen_unless_it_is_off_while_publishing(string step, bool refused)
    {
        var workflow = $"name: Sample\n\njobs:\n  build:\n    runs-on: ubuntu-latest\n    steps:\n      - name: Sample\n        {step}\n";

        CachedWhilePublishing(workflow).Count.ShouldBe(refused ? 1 : 0, step);
    }

    /// <summary>
    /// The steps that use a cache and do not carry <see cref="NotPublishing"/>: an <c>actions/cache</c> action, its
    /// restore or save half, and a setup action told to cache.
    /// </summary>
    private static List<string> CachedWhilePublishing(string workflow) =>
    [
        .. Jobs(workflow).SelectMany(job => Steps(job.Value).Select(step => (Job: job.Key, Step: step)))
                         .Where(entry => Regex.IsMatch(entry.Step, @"(?m)^\s*uses:\s*actions/cache(?:/[a-z]+)?@") || Regex.IsMatch(entry.Step, @"(?m)^\s+cache(?:-[a-z-]+)?:"))
                         .Where(entry => !Regex.IsMatch(entry.Step, $@"(?m)^\s*if:\s*{Regex.Escape(NotPublishing)}\s*$"))
                         .Select(entry => $"{entry.Job}: {entry.Step.Split('\n')[0].Trim()}")
    ];

    /// <summary>The jobs a job waits for, from its <c>needs</c> key, written as one name or as a list.</summary>
    private static string[] Needs(string job)
    {
        var needs = Regex.Match(job, @"(?m)^    needs:\s*\[?(?<jobs>[^\]\n]*?)\]?\s*$");

        return needs.Success ? needs.Groups["jobs"].Value.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries) : [];
    }

    /// <summary>
    /// A called workflow's <c>github.workflow</c> is its caller's name, and a concurrency group ignores case (KB-043).
    /// The build workflow's group under the release's call must differ from the release's own, or the call waits for its
    /// caller and the release never finishes.
    /// </summary>
    [Fact]
    public void A_call_from_the_release_never_shares_its_callers_concurrency_group()
    {
        var caller = Regex.Match(ReleaseWorkflow, @"(?m)^name:\s*(?<name>.+?)\s*$").Groups["name"].Value;
        string Group(string workflow) =>
            Regex.Match(workflow, @"(?m)^concurrency:\s*\n\s+group:\s*(?<group>.+?)\s*$").Groups["group"].Value.Replace("${{ github.workflow }}", caller, StringComparison.Ordinal);

        var release = Group(ReleaseWorkflow);
        var called = Group(BuildWorkflow);

        release.ShouldNotBeEmpty("release.yml has no workflow-level concurrency group.");
        called.ShouldNotBeEmpty("dotnet.yml has no workflow-level concurrency group.");
        string.Equals(release, called, StringComparison.OrdinalIgnoreCase).ShouldBeFalse(
            $"Under release.yml's call, dotnet.yml's concurrency group is {called}, the release's own ({release}) as GitHub compares groups: the call would wait for its caller.");
    }

    [Fact]
    public void The_nightly_run_dispatches_the_build_workflow()
    {
        var nightly = Workflow("nightly.yml");

        nightly.ShouldMatch(@"(?m)^\s+- cron:", "nightly.yml has no schedule.");
        nightly.ShouldContain("gh workflow run dotnet.yml --ref", Case.Sensitive, "nightly.yml does not dispatch dotnet.yml.");
        nightly.ShouldMatch(@"(?m)^\s+actions:\s*write\b", "nightly.yml cannot dispatch without actions: write.");
    }

    /// <summary>
    /// The release publishes the packages its own call of the build workflow packed (design/adr/0134): the artifacts
    /// published are the artifacts the smoke test installed, whatever the tag's diff. So the Pack job's steps carry no
    /// condition, <c>verify</c>, <c>publish</c> and <c>release</c> read the artifact that job uploads, by the name it
    /// uploads it under, and <c>verify</c> holds it to the version, the commit and the shipping projects with
    /// tools/ReleaseCheck (<c>PackagesTests</c> hold what that refuses).
    /// </summary>
    [Fact]
    public void The_release_publishes_the_packages_the_pack_job_packed()
    {
        var pack = Steps(Job(BuildWorkflow, "pack")).ToList();

        var upload = pack.Single(step => step.Contains("actions/upload-artifact@", StringComparison.Ordinal));
        var artifact = Regex.Match(upload, @"(?m)^\s+name:\s*(?<name>\S+)\s*$").Groups["name"].Value;
        artifact.ShouldNotBeEmpty("dotnet.yml:pack's upload names no artifact.");
        foreach (var glob in new[] { "dist/*.nupkg", "dist/*.snupkg", "dist/*.cdx.json" })
            upload.ShouldMatch($@"(?m)^\s+{Regex.Escape(glob)}\s*$", $"dotnet.yml:pack does not upload {glob}, which the release publishes or attaches.");

        var steps = new[]
        {
            ("build", pack.Single(step => Regex.IsMatch(step, @"(?m)^\s+run:\s*dotnet build CodoMetis\.TypeKit\.slnx -c Release\s*$"))),
            ("pack", pack.Single(step => Regex.IsMatch(step, @"(?m)^\s+run:\s*dotnet pack CodoMetis\.TypeKit\.slnx -c Release --no-build -o dist\s*$"))),
            ("smoke test", pack.Single(step => SmokeTestStep().IsMatch(step))),
            ("SBOM", pack.Single(step => step.Contains("dotnet cyclonedx", StringComparison.Ordinal))),
            ("upload", upload),
        };
        foreach (var (what, step) in steps)
            step.ShouldNotMatch(@"(?m)^\s+if:", $"dotnet.yml:pack's {what} step carries a condition; the release publishes what this job packs, smoke-tested, every time.");
        steps.Select(step => pack.IndexOf(step.Item2)).ShouldBeInOrder(SortDirection.Ascending, "dotnet.yml:pack no longer builds, packs, smoke-tests, writes the SBOMs and uploads in that order.");

        var verify = Job(ReleaseWorkflow, "verify");
        verify.ShouldNotMatch(JobKey("if", ".*"), "release.yml:verify carries a job-level condition; the release checks the packages of every tag.");

        foreach (var name in new[] { "verify", "publish", "release" })
        {
            var download = Steps(Job(ReleaseWorkflow, name)).SingleOrDefault(step => step.Contains("actions/download-artifact@", StringComparison.Ordinal));

            download.ShouldNotBeNull($"release.yml:{name} downloads no artifact, or more than one.");
            download.ShouldMatch($@"(?m)^\s+name:\s*{Regex.Escape(artifact)}\s*$", $"release.yml:{name} does not download `{artifact}`, the artifact dotnet.yml:pack uploads.");
            download.ShouldMatch(@"(?m)^\s+path:\s*dist\s*$", $"release.yml:{name} does not download the packages into dist.");
            download.ShouldNotMatch(@"(?m)^\s+if:", $"release.yml:{name}'s download carries a condition.");
        }

        var check = Steps(verify).SingleOrDefault(step => step.Contains($"{ReleaseCheck} packages dist", StringComparison.Ordinal));
        check.ShouldNotBeNull("release.yml:verify does not run release-check packages on the downloaded packages, so nothing holds them to the version or the commit.");
        check.ShouldNotMatch(@"(?m)^\s+if:", "release.yml:verify's check carries a condition.");
        check.ShouldContain("VERSION: ${{ needs.preflight.outputs.version }}", Case.Sensitive, "The check is not given the version preflight resolved.");
        foreach (var argument in new[] { @"--version ""$VERSION""", @"--commit ""$GITHUB_SHA""" })
            check.ShouldContain(argument, Case.Sensitive, $"release.yml:verify does not pass {argument} to the check.");
        verify.ShouldMatch(@"(?m)^\s+run:\s*dotnet build tools/ReleaseCheck -c Release\s*$", "release.yml:verify runs the check without building it in Release first.");
        verify.IndexOf("actions/download-artifact@", StringComparison.Ordinal).ShouldBeLessThan(verify.IndexOf($"{ReleaseCheck} packages", StringComparison.Ordinal),
            "release.yml:verify checks the packages before it has them.");
    }

    /// <summary>
    /// One build: the release builds, tests and packs nothing itself, and uploads no artifact of its own, so there is no
    /// second set of packages to publish in place of the one the lanes passed on. The only <c>dotnet</c> commands it
    /// runs evaluate the version, build and run its check, and push.
    /// </summary>
    [Fact]
    public void The_release_builds_nothing_a_second_time()
    {
        var allowed = new[]
        {
            "dotnet msbuild src/CodoMetis.TypeKit/CodoMetis.TypeKit.csproj -getProperty:Version",
            "dotnet build tools/ReleaseCheck -c Release",
            $"{ReleaseCheck} ",
            "dotnet nuget push ",
        };

        var commands = Jobs(ReleaseWorkflow).SelectMany(job => Steps(job.Value))
                                            .SelectMany(step => Regex.Matches(step, @"\bdotnet [^\n]*").Select(match => match.Value))
                                            .ToList();

        commands.Count.ShouldBeGreaterThanOrEqualTo(6, "Too few dotnet commands read from release.yml: the reader no longer finds them.");
        commands.Where(command => !allowed.Any(prefix => command.StartsWith(prefix, StringComparison.Ordinal)))
                .ShouldBeEmpty("release.yml runs these dotnet commands. It publishes what CI's Pack job packed and builds nothing but its check (design/adr/0134).");

        ReleaseWorkflow.ShouldNotContain("actions/upload-artifact@", Case.Sensitive, "release.yml uploads an artifact of its own; it publishes the one dotnet.yml:pack uploaded.");
        SmokeTestStep().IsMatch(ReleaseWorkflow).ShouldBeFalse("release.yml runs the smoke test itself; the Pack job of its call runs it on the packages it publishes.");
    }

    /// <summary>
    /// A preview's GitHub release is a prerelease and never Latest (design/adr/0130, design/adr/0134): the release job
    /// passes both flags, on the answer the preflight gave for the version, and neither for a stable version.
    /// </summary>
    [Fact]
    public void A_prerelease_is_a_GitHub_prerelease_and_never_Latest()
    {
        var create = Steps(Job(ReleaseWorkflow, "release")).Single(step => step.Contains("gh release create", StringComparison.Ordinal));

        create.ShouldContain("PRERELEASE: ${{ needs.preflight.outputs.prerelease }}", Case.Sensitive, "The release job does not read whether the version is a prerelease from preflight.");
        Regex.IsMatch(create, @"(?m)^\s+flags=\(\)\s*\n\s+if \[\[ ""\$PRERELEASE"" == ""true"" \]\]; then\s*\n\s+flags\+=\(--prerelease --latest=false\)\s*\n\s+fi\s*$")
             .ShouldBeTrue("The release job no longer adds `--prerelease --latest=false` for a prerelease, and only for one: a preview would become the repository's Latest release.");
        create.ShouldMatch(@"(?m)^\s+gh release create ""\$tag"" --verify-tag .*""\$\{flags\[@\]\}""\s*$", "The release job does not pass the flags to gh release create.");
        Regex.Matches(create, "--latest|--prerelease").Count.ShouldBe(2, "The release job names --latest or --prerelease outside the prerelease branch.");
    }

    /// <summary>A key of the job itself, at the job's indentation (four spaces), never a step's key of the same name.</summary>
    private static string JobKey(string key, string value) => $@"(?m)^    {key}:\s*{value}\s*$";


    /// <summary>
    /// Measured 2026-09-27: without the filter, the analyzer package's SBOM lists 13 Roslyn
    /// components while its nuspec declares no dependency at all. Measured 2026-09-28: the SDK adds
    /// <c>Microsoft.NET.ILLink.Tasks</c> to every <c>IsAotCompatible</c> project, build-only, and it
    /// reached the three run-time SBOMs while no nuspec names it. No project file declares it, so the
    /// build-only set is read from restore output, not from <c>PrivateAssets</c> in the project files.
    /// </summary>
    [Fact]
    public void Every_build_only_reference_is_excluded_from_the_SBOM_step()
    {
        var found = Repository.ShippingProjects().SelectMany(Repository.BuildOnlyPackages).ToList();

        found.Where(package => !package.AutoReferenced).ShouldNotBeEmpty(
            "No PrivateAssets=all reference found in restore output; the analyzer's Roslyn references are, so the discovery is broken.");
        found.Where(package => package.AutoReferenced).ShouldNotBeEmpty(
            "No build-only reference added by the SDK found in restore output; IsAotCompatible adds one, so the discovery is broken.");

        var buildOnly = found.Select(package => package.Id)
                             .Distinct(StringComparer.OrdinalIgnoreCase)
                             .Order(StringComparer.Ordinal)
                             .ToList();

        // One SBOM step, in the Pack job, whose SBOMs the release attaches. A second one would be a second filter to keep.
        var filters = Steps(Job(BuildWorkflow, "pack")).SelectMany(step => ExcludeFilter().Matches(step)).ToList();
        filters.Count.ShouldBe(1, "dotnet.yml:pack no longer has exactly one SBOM step with an --exclude-filter.");
        Jobs(ReleaseWorkflow).SelectMany(job => Steps(job.Value)).Where(step => step.Contains("cyclonedx", StringComparison.Ordinal))
                             .ShouldBeEmpty("release.yml writes SBOMs of its own; it attaches the ones dotnet.yml:pack wrote.");

        var excluded = filters[0].Groups["ids"].Value.Split(',').ToHashSet(StringComparer.OrdinalIgnoreCase);

        buildOnly.Where(reference => !excluded.Contains(reference)).ShouldBeEmpty(
            "dotnet.yml's SBOM step does not exclude these build-only references (suppressParent All in restore output, " +
            "written as PrivateAssets=all or added by the SDK), which no consumer receives. Add them to its comma-separated --exclude-filter.");
    }

    [Fact]
    public void The_SBOM_tool_is_pinned_in_the_tool_manifest()
    {
        var manifest = Path.Combine(Repository.Root, ".config", "dotnet-tools.json");

        File.Exists(manifest).ShouldBeTrue($"No tool manifest at {manifest}, and dotnet.yml's Pack job runs `dotnet tool restore`, which then does nothing.");
        File.ReadAllText(manifest).ShouldContain("\"cyclonedx\"", Case.Sensitive, "The tool manifest does not pin cyclonedx.");
    }

    /// <summary>One publishing path: a second one, holding an API key, is the one that skips a check.</summary>
    [Fact]
    public void Nothing_else_pushes_packages()
    {
        var pushers = SourceFiles(Repository.Root)
                               .Where(path => Path.GetExtension(path) is ".sh" or ".ps1" or ".yml" or ".yaml" or ".cmd")
                               .Where(path => Path.GetFileName(path) != ReleaseWorkflowFileName)
                               .Where(path => File.ReadAllText(path).Contains("nuget push", StringComparison.OrdinalIgnoreCase))
                               .Select(path => Path.GetRelativePath(Repository.Root, path))
                               .ToList();

        pushers.ShouldBeEmpty("These push packages beside release.yml. Publishing goes through release.yml and Trusted Publishing only.");
    }

    /// <summary>The repository's own files: no build output, no VCS or IDE state.</summary>
    private static IEnumerable<string> SourceFiles(string directory)
    {
        foreach (var file in Directory.EnumerateFiles(directory)) yield return file;

        foreach (var child in Directory.EnumerateDirectories(directory))
        {
            if (Path.GetFileName(child) is "bin" or "obj" or ".git" or ".idea" or "artifacts" or "TestResults" or "out") continue;

            foreach (var file in SourceFiles(child)) yield return file;
        }
    }

    private static string Workflow(string fileName) =>
        File.ReadAllText(Path.Combine(Repository.Root, ".github", "workflows", fileName));

    private static string Job(string workflow, string name) =>
        Jobs(workflow).TryGetValue(name, out var job) ? job : throw new ShouldAssertException($"The workflow has no '{name}' job.");

    /// <summary>Each job's text, from its key under <c>jobs:</c> to the next job's.</summary>
    private static Dictionary<string, string> Jobs(string workflow)
    {
        var jobs = workflow[(workflow.IndexOf("\njobs:", StringComparison.Ordinal) + 1)..];
        var keys = JobKey().Matches(jobs).ToList();

        return keys.Select((key, index) => (
                        name: key.Groups["name"].Value,
                        text: jobs[key.Index..(index + 1 < keys.Count ? keys[index + 1].Index : jobs.Length)]))
                   .ToDictionary(job => job.name, job => job.text);
    }

    /// <summary>Each step's text, without its comment lines, so a step is judged by what it runs, not by what its comment explains.</summary>
    private static IEnumerable<string> Steps(string job) =>
        StepStart().Split(job)
                   .Skip(1)
                   .Select(step => string.Join('\n', step.Split('\n').Where(line => !line.TrimStart().StartsWith('#'))));

    [GeneratedRegex(@"(?m)^  (?<name>[A-Za-z0-9_-]+):\s*$")]
    private static partial Regex JobKey();

    [GeneratedRegex(@"(?m)^\s+- (?=name:|uses:)")]
    private static partial Regex StepStart();

    [GeneratedRegex(@"\*\.\S*\.snupkg\b")]
    private static partial Regex SymbolPackageGlob();

    [GeneratedRegex(@"(?m)^\s+run:\s*dotnet tools/ConsumerSmokeTest/bin/Release/net10\.0/consumer-smoke-test\.dll")]
    private static partial Regex SmokeTestStep();

    [GeneratedRegex(@"(?m)^\s+run:\s*dotnet tools/ConsumerSmokeTest/bin/Release/net10\.0/consumer-smoke-test\.dll( \S+)* --sdk-alone( \S+)*\s*$")]
    private static partial Regex SdkAloneStep();

    [GeneratedRegex(@"(?m)^\s+run:\s*dotnet build (CodoMetis\.TypeKit\.slnx|tools/ConsumerSmokeTest)\s+-c Release\s*$")]
    private static partial Regex SmokeTestBuild();

    [GeneratedRegex(@"(?m)^\s+run:.*\bapt-get install\b.*\bclang\b.*\bzlib1g-dev\b")]
    private static partial Regex AotPrerequisites();

    [GeneratedRegex(@"(?m)^\s+id-token:\s*write")]
    private static partial Regex IdTokenWrite();

    [GeneratedRegex(@"(?m)^\s+contents:\s*write")]
    private static partial Regex ContentsWrite();

    [GeneratedRegex(@"--exclude-filter\s+(?<ids>[^\s\\]+)")]
    private static partial Regex ExcludeFilter();
}
