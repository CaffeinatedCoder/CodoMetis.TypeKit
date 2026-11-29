namespace CodoMetis.TypeKit.ReleaseCheck.Tests;

/// <summary>
/// A check built from other sources than the checkout holds says so and checks nothing: exit 3, the
/// difference, and the command that rebuilds it. A stale check would pass or fail a release by rules
/// nobody can read in the checkout.
/// </summary>
public sealed class StaleToolTests
{
    [Fact]
    public void A_tool_built_from_its_sources_runs()
    {
        using var sandbox = new ToolSandbox("ReleaseCheck", "release-check");

        sandbox.Run().Code.ShouldBe(2, "a usage error, so the tool ran");
    }

    [Fact]
    public void A_changed_source_stops_it()
    {
        using var sandbox = new ToolSandbox("ReleaseCheck", "release-check");
        File.AppendAllText(Path.Combine(sandbox.Repo, "tools", "ReleaseCheck", "Program.cs"), "\n// edited\n");

        var (code, output, _) = sandbox.Run();

        code.ShouldBe(3);
        output.ShouldStartWith("TOOL STALE: tools/ReleaseCheck was built from other sources than the checkout holds (tools/ReleaseCheck/Program.cs differs)");
        output.ShouldContain("rebuild it: dotnet build tools/ReleaseCheck -c ");
    }
}
