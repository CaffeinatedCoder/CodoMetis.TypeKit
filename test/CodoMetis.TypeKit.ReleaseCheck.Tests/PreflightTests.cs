namespace CodoMetis.TypeKit.ReleaseCheck.Tests;

/// <summary>
/// The releases the preflight must let through to CI and the ones it must stop, one rule at a time. Each case
/// writes a changelog and runs the built tool on it as its own process, the way release.yml's first job does.
/// Each failing case starts from a release in order and breaks one thing, so a case that fails proves the rule
/// it names; each rule was also proved by deleting it from the tool and watching its cases fail.
/// </summary>
public sealed class PreflightTests(PreflightTests.Sandbox sandbox) : IClassFixture<PreflightTests.Sandbox>
{
    public sealed class Sandbox : IDisposable
    {
        public ToolSandbox Tool { get; } = new("ReleaseCheck", "release-check");

        public void Dispose() => Tool.Dispose();
    }

    private const string Preview = "2.4.0-preview.1";

    /// <summary>A changelog as the repository writes it: the version being released first, older ones below.</summary>
    private static string Changelog(string heading) =>
        $"# Changelog\n\nEntries are newest first.\n\n{heading}\n\n### Added\n\n- Something.\n\n## 2.3.1 — 2026-10-31\n\n- Earlier.\n";

    private sealed record Release(string Version, string Ref, string Heading, string Publishing = "true");

    private static readonly Release Stable = new("2.4.0", "refs/tags/v2.4.0", "## 2.4.0 — 2027-01-08");

    private static readonly Release PreviewRelease = new(Preview, $"refs/tags/v{Preview}", $"## {Preview} — 2026-12-01");

    private (int Code, string Output, string Written, string Summary) Check(Release release, string? changelog = null)
    {
        var id = Guid.NewGuid().ToString("N");
        var file = Path.Combine(sandbox.Tool.Work, $"{id}.changelog");
        var output = Path.Combine(sandbox.Tool.Work, $"{id}.output");
        var summary = Path.Combine(sandbox.Tool.Work, $"{id}.summary");
        File.WriteAllText(file, changelog ?? Changelog(release.Heading));

        var (code, text, _) = sandbox.Tool.Run(arguments:
            ["preflight", "--version", release.Version, "--ref", release.Ref, "--publishing", release.Publishing, "--changelog", file, "--output", output, "--summary", summary]);

        return (code, text, File.Exists(output) ? File.ReadAllText(output) : "", File.Exists(summary) ? File.ReadAllText(summary) : "");
    }

    private void Passes(Release release, string written)
    {
        var (code, output, outputs, _) = Check(release);

        code.ShouldBe(0, output);
        output.ShouldNotContain("::error::");
        outputs.ShouldBe(written);
    }

    private void Fails(Release release, string problem, string? changelog = null)
    {
        var (code, output, outputs, _) = Check(release, changelog);

        code.ShouldBe(1, output);
        output.ShouldContain($"::error::{problem}", customMessage: output);
        outputs.ShouldBeEmpty("a release the preflight stops hands no version to the jobs after it");
    }

    [Fact]
    public void A_stable_tag_on_a_dated_section_passes() => Passes(Stable, "version=2.4.0\nprerelease=false\n");

    [Fact]
    public void A_preview_tag_on_a_dated_section_passes_as_a_prerelease() => Passes(PreviewRelease, $"version={Preview}\nprerelease=true\n");

    [Theory]
    [InlineData("1.0.0-rc.1")]
    [InlineData("3.0.0-alpha")]
    [InlineData("2.4.0-preview.12")]
    [InlineData("2.4.0-0.3.x-y")]
    public void Each_prerelease_shape_is_a_prerelease(string version) =>
        Passes(new Release(version, $"refs/tags/v{version}", $"## {version} — 2026-12-01"), $"version={version}\nprerelease=true\n");

    [Theory]
    [InlineData("2.4.0", "refs/tags/v2.4.1")]
    [InlineData("2.4.0", "refs/tags/2.4.0")]
    [InlineData("2.4.0", "refs/tags/V2.4.0")]
    [InlineData("2.4.0", "refs/tags/v2.4.0-preview.1")]
    [InlineData(Preview, "refs/tags/v2.4.0")]
    [InlineData(Preview, "refs/tags/v2.4.0-preview.2")]
    [InlineData(Preview, "refs/tags/v2.4.0-preview")]
    [InlineData(Preview, "refs/tags/v2.4.0-preview.1 ")]
    public void A_tag_that_is_not_v_and_the_version_fails(string version, string reference) =>
        Fails(new Release(version, reference, $"## {version} — 2026-12-01"),
            $"Tag {reference["refs/tags/".Length..]} does not match Directory.Build.props ({version}).");

    [Theory]
    [InlineData("2.4.0")]
    [InlineData(Preview)]
    public void A_tag_on_a_section_still_unreleased_fails(string version) =>
        Fails(new Release(version, $"refs/tags/v{version}", $"## {version} — Unreleased"),
            $"CHANGELOG.md still reads '## {version} — Unreleased'. Date the section (CONTRIBUTING.md, Releasing) and re-tag.");

    /// <summary>A dispatch that rehearses, from a branch whose section is not dated yet, is what the dry run is for.</summary>
    [Fact]
    public void A_dry_run_from_a_branch_passes_on_an_unreleased_section() =>
        Passes(new Release(Preview, "refs/heads/release/2.4.0", $"## {Preview} — Unreleased", Publishing: "false"), $"version={Preview}\nprerelease=true\n");

    /// <summary>A dispatch with the dry run off publishes, tag or no tag, so it is held to the dated heading as a tag is.</summary>
    [Fact]
    public void A_publishing_run_from_a_branch_fails_on_an_unreleased_section() =>
        Fails(new Release(Preview, "refs/heads/release/2.4.0", $"## {Preview} — Unreleased"),
            $"CHANGELOG.md still reads '## {Preview} — Unreleased'. Date the section (CONTRIBUTING.md, Releasing).");

    [Fact]
    public void A_dry_run_on_a_tag_is_held_as_the_tag_is() =>
        Fails(new Release(Preview, $"refs/tags/v{Preview}", $"## {Preview} — Unreleased", Publishing: "false"), "CHANGELOG.md still reads");

    /// <summary>
    /// One section per published version (decision 130): the stable version is not documented by a preview's
    /// section, nor a preview by the one before it or by the stable's.
    /// </summary>
    [Theory]
    [InlineData("2.4.0", "## 2.4.0-preview.1 — 2026-12-01")]
    [InlineData("2.4.0-preview.2", "## 2.4.0-preview.1 — 2026-12-01")]
    [InlineData("2.4.0-preview.1", "## 2.4.0 — 2027-01-08")]
    [InlineData("2.4.0", "## 2.4.00 — 2027-01-08")]
    [InlineData("2.4.0", "### 2.4.0 — 2027-01-08")]
    [InlineData("2.4.0", "## 2.4.0")]
    [InlineData("2.4.0", "## 2.4.0 - 2027-01-08")]
    public void A_version_without_its_own_section_fails(string version, string heading) =>
        Fails(new Release(version, $"refs/tags/v{version}", heading), $"CHANGELOG.md has no '## {version} — <date>' section.");

    [Theory]
    [InlineData("2027-13-01")]
    [InlineData("2027-02-30")]
    [InlineData("08.01.2027")]
    [InlineData("unreleased")]
    [InlineData("soon")]
    public void A_heading_that_names_neither_a_date_nor_Unreleased_fails(string date) =>
        Fails(Stable with { Heading = $"## 2.4.0 — {date}" }, $"CHANGELOG.md's heading '## 2.4.0 — {date}' names neither a date (yyyy-mm-dd) nor Unreleased.");

    [Theory]
    [InlineData("2.4")]
    [InlineData("2.4.0.1")]
    [InlineData("v2.4.0")]
    [InlineData("2.4.0-")]
    [InlineData("2.4.0-preview..1")]
    [InlineData("2.4.0+build.5")]
    [InlineData("2.4.0-preview.1+build")]
    [InlineData("2.4.x")]
    public void A_version_that_is_no_package_version_fails(string version) =>
        Fails(new Release(version, "refs/heads/release/2.4.0", $"## {version} — 2026-12-01", Publishing: "false"),
            $"The Version property is '{version}', which is not <major>.<minor>.<patch> with an optional -<prerelease>.");

    [Fact]
    public void A_changelog_with_Windows_line_endings_is_read_the_same()
    {
        var (code, output, outputs, _) = Check(PreviewRelease, Changelog(PreviewRelease.Heading).Replace("\n", "\r\n"));

        code.ShouldBe(0, output);
        outputs.ShouldBe($"version={Preview}\nprerelease=true\n");
    }

    [Fact]
    public void Every_problem_is_named_at_once()
    {
        var (code, output, _, _) = Check(new Release("2.4.0", "refs/tags/v2.4.1", "## 2.4.0 — Unreleased"));

        code.ShouldBe(1, output);
        output.ShouldContain("::error::Tag v2.4.1 does not match");
        output.ShouldContain("::error::CHANGELOG.md still reads");
    }

    [Fact]
    public void The_summary_says_what_is_released()
    {
        var (_, _, _, summary) = Check(PreviewRelease);

        summary.ShouldContain($"### Release {Preview}");
        summary.ShouldContain("A prerelease: its GitHub release is marked as one and is not Latest.");
        summary.ShouldContain($"Tag `v{Preview}`, publishing after approval.");
        summary.ShouldContain($"`## {Preview} — 2026-12-01`");
    }

    [Theory]
    [InlineData("preflight")]
    [InlineData("preflight", "--version", "2.4.0", "--ref", "refs/tags/v2.4.0", "--publishing", "true")]
    [InlineData("preflight", "--version", "2.4.0", "--ref", "refs/tags/v2.4.0", "--publishing", "yes", "--changelog", "x")]
    [InlineData("preflight", "--version", "2.4.0", "--ref", "refs/tags/v2.4.0", "--publishing", "true", "--changelog", "x", "--tag", "v2.4.0")]
    [InlineData("preflight", "--version", "2.4.0", "--version", "2.4.1", "--ref", "r", "--publishing", "true", "--changelog", "x")]
    [InlineData("check")]
    public void A_call_the_tool_does_not_know_is_a_usage_error(params string[] arguments)
    {
        var (code, output, _) = sandbox.Tool.Run(arguments: arguments);

        code.ShouldBe(2, output);
        output.ShouldContain("Usage: dotnet tools/ReleaseCheck/bin/Release/net10.0/release-check.dll");
    }

    [Fact]
    public void A_changelog_that_is_not_there_is_no_pass()
    {
        var (code, output, _) = sandbox.Tool.Run(arguments:
            ["preflight", "--version", "2.4.0", "--ref", "refs/tags/v2.4.0", "--publishing", "true", "--changelog", Path.Combine(sandbox.Tool.Work, "none")]);

        code.ShouldBe(2, output);
        output.ShouldContain("::error::");
    }
}
