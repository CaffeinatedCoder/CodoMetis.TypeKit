using System.IO.Compression;
using System.Text;

namespace CodoMetis.TypeKit.ReleaseCheck.Tests;

/// <summary>
/// The package sets the check must hand to the approval and the ones it must stop, one rule at a time. Each case
/// writes a throwaway repository with its shipping projects and a directory of packages as CI's Pack job uploads
/// them, and runs the built tool on it as its own process, the way release.yml's verify job does. Each failing case
/// starts from <see cref="InOrder"/>, which passes, and breaks one thing; each rule was also proved by deleting
/// it from the tool and watching its cases fail.
/// </summary>
public sealed class PackagesTests : IDisposable
{
    private const string Version = "2.4.0-preview.1";
    private const string Commit = "4a68930b8806292d802de5f3e9c1c55ca3d16b80";

    private const string Library = "Kit.EntityFrameworkCore";
    private const string Single = "Kit";
    private const string Analyzers = "Kit.Analyzers";

    private readonly ToolSandbox _tool = new("ReleaseCheck", "release-check");
    private readonly string _packages;

    public PackagesTests()
    {
        _packages = Path.Combine(_tool.Work, "dist");
        Directory.CreateDirectory(_packages);

        // Three shipping projects, and beside them what src/ also holds and is no package: a nested project and a folder without one.
        foreach (var id in new[] { Library, Single, Analyzers })
            Write(Path.Combine(_tool.Repo, "src", id, $"{id}.csproj"), "<Project />");
        Write(Path.Combine(_tool.Repo, "src", Analyzers, "CodeFixes", "Kit.Analyzers.CodeFixes.csproj"), "<Project />");
        Write(Path.Combine(_tool.Repo, "src", "Notes", "readme.txt"), "no project");
    }

    public void Dispose() => _tool.Dispose();

    /// <summary>One package as pack writes it: its nuspec, and per target the assembly and its documentation.</summary>
    private sealed record Package(
        string Id,
        string[] Targets,
        string[] Groups,
        string Version = Version,
        string? Commit = Commit,
        string? NuspecId = null,
        string? FileVersion = null,
        bool Symbols = true,
        bool Sbom = true,
        string[]? WithoutAssembly = null);

    /// <summary>Two targets with a group each, one target, and an analyzer package: no <c>lib/</c>, so no symbols.</summary>
    private static readonly Package[] InOrder =
    [
        new(Library, ["net10.0", "net11.0"], ["net10.0", "net11.0"]),
        new(Single, ["net10.0"], ["net10.0"]),
        new(Analyzers, [], [".NETStandard2.0"], Symbols: false),
    ];

    private static Package[] With(Package changed) => [.. InOrder.Select(package => package.Id == changed.Id ? changed : package)];

    private (int Code, string Output, string Summary) Check(Package[] packages, Action<string>? also = null)
    {
        foreach (var file in Directory.GetFiles(_packages)) File.Delete(file);
        foreach (var package in packages) Pack(package);
        also?.Invoke(_packages);

        var summary = Path.Combine(_tool.Work, $"{Guid.NewGuid():N}.summary");
        var (code, output, _) = _tool.Run(arguments: ["packages", _packages, "--version", Version, "--commit", Commit, "--summary", summary]);

        return (code, output, File.Exists(summary) ? File.ReadAllText(summary) : "");
    }

    private void Fails(Package[] packages, string problem, Action<string>? also = null)
    {
        var (code, output, _) = Check(packages, also);

        code.ShouldBe(1, output);
        output.ShouldContain($"::error::{problem}", customMessage: output);
    }

    [Fact]
    public void The_packages_of_every_shipping_project_at_the_version_and_the_commit_pass()
    {
        var (code, output, summary) = Check(InOrder);

        code.ShouldBe(0, output);
        output.ShouldNotContain("::error::");
        summary.ShouldContain($"### Packages of {Version}, packed by CI from {Commit}");
        summary.ShouldContain($"| `{Library}` | net10.0, net11.0 | yes | yes |");
        summary.ShouldContain($"| `{Single}` | net10.0 | yes | yes |");
        summary.ShouldContain($"| `{Analyzers}` | none (no `lib/`) | no | yes |");
    }

    [Fact]
    public void A_shipping_project_without_its_package_fails() =>
        Fails([.. InOrder.Where(package => package.Id != Single)], $"No {Single}.{Version}.nupkg: CI packed no {Single} at {Version}.");

    /// <summary>The Version property moved after the pack, or the artifact is another run's: the file is there, at another version.</summary>
    [Fact]
    public void A_package_at_another_version_fails()
    {
        var stale = With(InOrder[1] with { FileVersion = "2.3.1", Version = "2.3.1" });

        Fails(stale, $"No {Single}.{Version}.nupkg");
        Fails(stale, $"{Single}.2.3.1.nupkg is not a package, symbol package or SBOM of a shipping project at {Version}.");
    }

    [Fact]
    public void A_package_whose_nuspec_carries_another_version_fails() =>
        Fails(With(InOrder[0] with { Version = "2.4.0", FileVersion = Version }), $"{Library}.{Version}.nupkg's nuspec carries version '2.4.0', not {Version}.");

    [Fact]
    public void A_package_whose_nuspec_names_another_package_fails() =>
        Fails(With(InOrder[1] with { NuspecId = "Kit.Core", Targets = [], Groups = [], Symbols = false }), $"{Single}.{Version}.nupkg's nuspec names the package 'Kit.Core'.");

    [Theory]
    [InlineData("77a8bf3d1c0e4f6a9b2d5c8e7f1a3b4c5d6e7f80", "77a8bf3d1c0e4f6a9b2d5c8e7f1a3b4c5d6e7f80")]
    [InlineData("4a68930", "4a68930")]
    [InlineData(null, "(none recorded)")]
    public void A_package_packed_from_another_commit_fails(string? commit, string named) =>
        Fails(With(InOrder[0] with { Commit = commit }),
            $"{Library}.{Version}.nupkg was packed from commit {named}, not from {Commit}, the commit this run publishes.");

    [Fact]
    public void A_package_with_an_assembly_and_no_symbol_package_fails() =>
        Fails(With(InOrder[1] with { Symbols = false }), $"No {Single}.{Version}.snupkg: {Single} packs an assembly and was packed without symbols.");

    [Theory]
    [InlineData(Library)]
    [InlineData(Analyzers)]
    public void A_package_without_its_SBOM_fails(string id) =>
        Fails(With(InOrder.Single(package => package.Id == id) with { Sbom = false }), $"No {id}.{Version}.cdx.json");

    /// <summary>A test project, a tool or the benchmarks that packs (PackabilityTests), or anything the artifact's globs let in.</summary>
    [Theory]
    [InlineData("Kit.Tests.2.4.0-preview.1.nupkg")]
    [InlineData("Kit.2.4.0-preview.2.snupkg")]
    [InlineData("Kit.Other.2.4.0-preview.1.cdx.json")]
    [InlineData("notes.txt")]
    public void A_file_no_shipping_project_accounts_for_fails(string file) =>
        Fails(InOrder, $"{file} is not a package, symbol package or SBOM of a shipping project at {Version}.", directory => File.WriteAllText(Path.Combine(directory, file), ""));

    /// <summary>The symbol package of a package with no assembly is as unaccounted for as any other file would be.</summary>
    [Fact]
    public void An_analyzer_package_may_have_a_symbol_package_or_none()
    {
        Check(InOrder).Code.ShouldBe(0);
        Check(With(InOrder[2] with { Symbols = true })).Code.ShouldBe(0);
    }

    [Fact]
    public void A_target_with_an_assembly_and_no_dependency_group_fails() =>
        Fails(With(InOrder[0] with { Groups = ["net10.0"] }),
            $"{Library}.{Version}.nupkg has an assembly for net11.0 and no dependency group for it, so net11.0 resolves another target's dependencies.");

    [Fact]
    public void A_dependency_group_for_a_target_with_no_assembly_fails() =>
        Fails(With(InOrder[0] with { Targets = ["net10.0"] }),
            $"{Library}.{Version}.nupkg has a dependency group for net11.0 and no assembly for it, so net11.0 gets another target's assembly.");

    [Fact]
    public void A_target_folder_without_the_packages_assembly_fails() =>
        Fails(With(InOrder[0] with { WithoutAssembly = ["net11.0"] }), $"{Library}.{Version}.nupkg has lib/net11.0/ without {Library}.dll.");

    [Fact]
    public void Every_problem_is_named_at_once()
    {
        var (code, output, _) = Check([InOrder[0] with { Commit = null, Sbom = false }, InOrder[2]]);

        code.ShouldBe(1, output);
        output.Split('\n').Count(line => line.StartsWith("::error::", StringComparison.Ordinal)).ShouldBe(3, output);
    }

    [Fact]
    public void A_directory_that_is_not_there_is_no_pass()
    {
        var (code, output, _) = _tool.Run(arguments: ["packages", Path.Combine(_tool.Work, "none"), "--version", Version, "--commit", Commit]);

        code.ShouldBe(2, output);
        output.ShouldContain("::error::");
    }

    [Fact]
    public void A_package_that_cannot_be_read_is_no_pass()
    {
        var (code, output, _) = Check(InOrder, directory => File.WriteAllText(Path.Combine(directory, $"{Single}.{Version}.nupkg"), "not a zip"));

        code.ShouldBe(2, output);
        output.ShouldContain("::error::");
    }

    [Fact]
    public void A_repository_without_shipping_projects_is_no_pass()
    {
        Directory.Delete(Path.Combine(_tool.Repo, "src"), recursive: true);

        var (code, output, _) = Check(InOrder);

        code.ShouldBe(2, output);
        output.ShouldContain("No shipping project under");
    }

    [Theory]
    [InlineData("packages")]
    [InlineData("packages", "dist", "--version", "2.4.0")]
    [InlineData("packages", "dist", "--commit", "abc")]
    [InlineData("packages", "dist", "--version", "2.4.0", "--commit", "abc", "--source", "src")]
    public void A_call_the_tool_does_not_know_is_a_usage_error(params string[] arguments)
    {
        var (code, output, _) = _tool.Run(arguments: arguments);

        code.ShouldBe(2, output);
        output.ShouldContain("Usage: dotnet tools/ReleaseCheck/bin/Release/net10.0/release-check.dll");
    }

    private void Pack(Package package)
    {
        var name = $"{package.Id}.{package.FileVersion ?? package.Version}";

        using (var archive = ZipFile.Open(Path.Combine(_packages, $"{name}.nupkg"), ZipArchiveMode.Create))
        {
            var repository = package.Commit is null ? "" : $"""<repository type="git" url="https://example.org/kit" commit="{package.Commit}" />""";
            var groups = string.Concat(package.Groups.Select(target => $"""<group targetFramework="{target}"><dependency id="Other" version="1.0.0" /></group>"""));

            Entry(archive, $"{package.Id}.nuspec", $"""
                <?xml version="1.0" encoding="utf-8"?>
                <package xmlns="http://schemas.microsoft.com/packaging/2013/05/nuspec.xsd">
                  <metadata>
                    <id>{package.NuspecId ?? package.Id}</id>
                    <version>{package.Version}</version>
                    {repository}
                    <dependencies>{groups}</dependencies>
                  </metadata>
                </package>
                """);
            Entry(archive, "README.md", "a package");

            foreach (var target in package.Targets)
            {
                if (package.WithoutAssembly?.Contains(target) != true) Entry(archive, $"lib/{target}/{package.Id}.dll", "");
                Entry(archive, $"lib/{target}/{package.Id}.xml", "<doc />");
            }
            if (package.Targets.Length == 0) Entry(archive, $"analyzers/dotnet/cs/{package.Id}.dll", "");
        }

        if (package.Symbols) File.WriteAllText(Path.Combine(_packages, $"{name}.snupkg"), "");
        if (package.Sbom) File.WriteAllText(Path.Combine(_packages, $"{name}.cdx.json"), "{}");
    }

    private static void Entry(ZipArchive archive, string name, string content)
    {
        using var stream = archive.CreateEntry(name).Open();
        stream.Write(Encoding.UTF8.GetBytes(content));
    }

    private static void Write(string path, string content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
    }
}
