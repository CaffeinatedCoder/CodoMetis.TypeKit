// The checks of .github/workflows/release.yml that read text and packages
// (design/adr/0134-the-release-publishes-the-packages-ci-packed.md). The workflow builds nothing a second
// time: it publishes the packages its own call of dotnet.yml packed and smoke-tested, so these two checks are
// what stands between a tag and CI, and between CI's artifact and the approval.
//
//   release-check preflight --version <version> --ref <ref> --publishing <true|false> --changelog <file>
//                           [--output <file>] [--summary <file>]
//       Before CI. The version is the Version property as MSBuild evaluates it, <major>.<minor>.<patch> with
//       an optional -<prerelease>. A tag is v<version>, exactly. The changelog has the version's section, and
//       for a tag or a run that publishes its heading carries the release date, not `Unreleased`: a preview's
//       as a stable version's. Writes `version` and `prerelease` to the output file.
//
//   release-check packages <directory> --version <version> --commit <sha> [--summary <file>]
//       Before the approval, on the artifact CI's Pack job uploaded. Every shipping project (src/<Id>/<Id>.csproj)
//       has its <Id>.<version>.nupkg, whose nuspec names that id, that version and that commit, its symbol
//       package where it packs an assembly, and its SBOM; nothing else is in the directory. Every target
//       framework of a package has the package's assembly and its own dependency group, so no consumer gets
//       one target's assembly with another's dependencies.
//
// Each problem is printed as a GitHub annotation (::error::). Exit 0 is a pass, 1 a release with a problem,
// 2 a usage error or a file that cannot be read, 3 a tool built from other sources than the checkout holds,
// which names the command that rebuilds it.
using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

Console.Out.NewLine = "\n";
Console.Error.NewLine = "\n";

var root = SourceFingerprint.FindRoot();
var stale = SourceFingerprint.Difference(root);
if (stale is not null)
{
    Console.WriteLine($"TOOL STALE: {SourceFingerprint.Project} was built from other sources than the checkout holds ({stale})");
    Console.WriteLine($"      rebuild it: {SourceFingerprint.RebuildCommand}");
    return SourceFingerprint.StaleExitCode;
}

try
{
    return args switch
    {
        ["preflight", .. var rest] when Options.Parse(rest, ["version", "ref", "publishing", "changelog", "output", "summary"]) is { } options
                                        && Options.Has(options, "version", "ref", "publishing", "changelog")
                                        && options["publishing"] is "true" or "false" => Preflight.Run(options),
        ["packages", var directory, .. var rest] when Options.Parse(rest, ["version", "commit", "summary"]) is { } options
                                                      && Options.Has(options, "version", "commit") => Packages.Run(root!, directory, options),
        _ => Usage(),
    };
}
catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException or XmlException)
{
    Console.Error.WriteLine($"::error::{e.Message}");
    return 2;
}

static int Usage()
{
    Console.Error.WriteLine("Usage: dotnet tools/ReleaseCheck/bin/Release/net10.0/release-check.dll");
    Console.Error.WriteLine("         preflight --version <version> --ref <ref> --publishing <true|false> --changelog <file> [--output <file>] [--summary <file>]");
    Console.Error.WriteLine("         packages <directory> --version <version> --commit <sha> [--summary <file>]");
    return 2;
}

static class Options
{
    // `--name value` pairs, each name one of those allowed and given once; null for anything else.
    public static Dictionary<string, string>? Parse(string[] args, string[] allowed)
    {
        var options = new Dictionary<string, string>(StringComparer.Ordinal);
        for (var i = 0; i < args.Length; i += 2)
        {
            if (i + 1 >= args.Length || !args[i].StartsWith("--", StringComparison.Ordinal)) return null;
            var name = args[i][2..];
            if (!allowed.Contains(name) || !options.TryAdd(name, args[i + 1])) return null;
        }
        return options;
    }

    public static bool Has(Dictionary<string, string> options, params string[] required) => required.All(options.ContainsKey);
}

static class Report
{
    // The problems as annotations and exit 1, or the summary and exit 0. The summary file is the job's, appended to.
    public static int Finish(List<string> problems, string summary, string? summaryFile, string remedy)
    {
        Console.Write(summary);
        if (summaryFile is not null) File.AppendAllText(summaryFile, summary);
        if (problems.Count == 0) return 0;

        foreach (var problem in problems) Console.WriteLine($"::error::{problem}");
        Console.WriteLine(remedy);
        return 1;
    }
}

static partial class Preflight
{
    // What a package version may be here: SemVer 2 without build metadata, which nuget.org drops from a version's identity.
    [GeneratedRegex(@"^[0-9]+\.[0-9]+\.[0-9]+(?<prerelease>-[0-9A-Za-z-]+(?:\.[0-9A-Za-z-]+)*)?$", RegexOptions.CultureInvariant)]
    private static partial Regex Version();

    // A version's heading as CHANGELOG.md writes it and ChangelogTests holds it: `## <version> — <date>` or `## <version> — Unreleased`.
    [GeneratedRegex(@"^## (?<version>\S+) — (?<date>\S+)[ \t]*\r?$", RegexOptions.Multiline | RegexOptions.CultureInvariant)]
    private static partial Regex Heading();

    public static int Run(Dictionary<string, string> options)
    {
        var version = options["version"].Trim();
        var reference = options["ref"];
        var publishing = options["publishing"] == "true";
        var changelog = File.ReadAllText(options["changelog"]);

        var problems = new List<string>();
        var shape = Version().Match(version);
        if (!shape.Success)
            problems.Add($"The Version property is '{version}', which is not <major>.<minor>.<patch> with an optional -<prerelease>.");

        const string tags = "refs/tags/";
        var tag = reference.StartsWith(tags, StringComparison.Ordinal) ? reference[tags.Length..] : null;
        if (tag is not null && tag != $"v{version}")
            problems.Add($"Tag {tag} does not match Directory.Build.props ({version}). Bump the version and re-tag rather than publishing a version nothing documents.");

        // The section is the GitHub release's notes and every package's, and its heading says whether the release
        // was prepared. A tag, or a run that publishes, on a version still marked Unreleased came too early.
        var heading = Heading().Matches(changelog).FirstOrDefault(match => match.Groups["version"].Value == version);
        var date = heading?.Groups["date"].Value;
        var dated = date is not null && DateOnly.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _);
        if (heading is null)
            problems.Add($"CHANGELOG.md has no '## {version} — <date>' section.");
        else if (!dated && date != "Unreleased")
            problems.Add($"CHANGELOG.md's heading '{heading.Value.TrimEnd()}' names neither a date (yyyy-mm-dd) nor Unreleased.");
        else if (!dated && (tag is not null || publishing))
            problems.Add($"CHANGELOG.md still reads '{heading.Value.TrimEnd()}'. Date the section (CONTRIBUTING.md, Releasing){(tag is not null ? " and re-tag" : "")}.");

        var prerelease = shape.Groups["prerelease"].Success;
        if (problems.Count == 0 && options.TryGetValue("output", out var output))
            File.AppendAllText(output, $"version={version}\nprerelease={(prerelease ? "true" : "false")}\n");

        var summary = new StringBuilder();
        summary.Append($"### Release {version}\n\n");
        summary.Append($"- {(prerelease ? "A prerelease: its GitHub release is marked as one and is not Latest." : "A stable version.")}\n");
        summary.Append($"- {(tag is not null ? $"Tag `{tag}`" : $"No tag (`{reference}`)")}, {(publishing ? "publishing after approval" : "a dry run: nothing is pushed")}.\n");
        summary.Append($"- Changelog: {(heading is null ? "no section" : $"`{heading.Value.TrimEnd()}`")}.\n\n");

        return Report.Finish(problems, summary.ToString(), options.GetValueOrDefault("summary"), "See CONTRIBUTING.md, \"Releasing\".");
    }
}

static class Packages
{
    private sealed record Package(string Id, string Version, string? Commit, IReadOnlyList<string> AssemblyTargets, IReadOnlyList<string> LibraryTargets, IReadOnlyList<string> DependencyTargets);

    public static int Run(string root, string directory, Dictionary<string, string> options)
    {
        var version = options["version"].Trim();
        var commit = options["commit"].Trim();
        var problems = new List<string>();

        if (!Directory.Exists(directory))
        {
            Console.Error.WriteLine($"::error::{directory} does not exist: CI's Pack job uploaded no packages for this run.");
            return 2;
        }

        // The shipping projects, as the conventions tests and both workflows discover them: src/<Id>/<Id>.csproj.
        var source = Path.Combine(root, "src");
        var ids = Directory.Exists(source)
            ? Directory.GetDirectories(source).Select(Path.GetFileName).OfType<string>()
                       .Where(name => File.Exists(Path.Combine(source, name, $"{name}.csproj")))
                       .Order(StringComparer.Ordinal).ToList()
            : [];
        if (ids.Count == 0)
        {
            Console.Error.WriteLine($"::error::No shipping project under {source}, so there is nothing to hold the packages to.");
            return 2;
        }

        var files = Directory.GetFiles(directory).Select(Path.GetFileName).OfType<string>().Order(StringComparer.Ordinal).ToList();
        var expected = new HashSet<string>(StringComparer.Ordinal);
        var rows = new List<string>();

        foreach (var id in ids)
        {
            var nupkg = $"{id}.{version}.nupkg";
            var symbols = $"{id}.{version}.snupkg";
            var sbom = $"{id}.{version}.cdx.json";
            expected.UnionWith([nupkg, symbols, sbom]);

            if (!files.Contains(nupkg, StringComparer.Ordinal))
            {
                problems.Add($"No {nupkg}: CI packed no {id} at {version}.");
                continue;
            }

            var package = Read(Path.Combine(directory, nupkg));
            if (package.Id != id) problems.Add($"{nupkg}'s nuspec names the package '{package.Id}'.");
            if (package.Version != version) problems.Add($"{nupkg}'s nuspec carries version '{package.Version}', not {version}.");
            if (package.Commit != commit)
                problems.Add($"{nupkg} was packed from commit {package.Commit ?? "(none recorded)"}, not from {commit}, the commit this run publishes.");

            // A lib/<target>/ folder without the package's own assembly, a target with an assembly and no dependency
            // group, and a group for a target with no assembly each hand a consumer one target's assembly with another's
            // dependencies (the MissingMethodException of #285 and #286).
            foreach (var target in package.LibraryTargets.Except(package.AssemblyTargets, StringComparer.OrdinalIgnoreCase))
                problems.Add($"{nupkg} has lib/{target}/ without {id}.dll.");
            if (package.AssemblyTargets.Count > 0)
            {
                foreach (var target in package.AssemblyTargets.Except(package.DependencyTargets, StringComparer.OrdinalIgnoreCase))
                    problems.Add($"{nupkg} has an assembly for {target} and no dependency group for it, so {target} resolves another target's dependencies.");
                foreach (var target in package.DependencyTargets.Except(package.AssemblyTargets, StringComparer.OrdinalIgnoreCase))
                    problems.Add($"{nupkg} has a dependency group for {target} and no assembly for it, so {target} gets another target's assembly.");
            }

            var hasSymbols = files.Contains(symbols, StringComparer.Ordinal);
            var hasSbom = files.Contains(sbom, StringComparer.Ordinal);
            if (package.AssemblyTargets.Count > 0 && !hasSymbols) problems.Add($"No {symbols}: {id} packs an assembly and was packed without symbols.");
            if (!hasSbom) problems.Add($"No {sbom}: the SBOM step wrote none for {id}, and the GitHub release attaches one per package.");

            rows.Add($"| `{id}` | {(package.AssemblyTargets.Count > 0 ? string.Join(", ", package.AssemblyTargets) : "none (no `lib/`)")} | {(hasSymbols ? "yes" : "no")} | {(hasSbom ? "yes" : "no")} |\n");
        }

        // Anything else would be pushed with the packages or attached to the release: another version left behind, a
        // package no shipping project packs, a file the globs of the publish and release jobs do not expect.
        foreach (var file in files.Where(file => !expected.Contains(file)))
            problems.Add($"{file} is not a package, symbol package or SBOM of a shipping project at {version}.");

        var summary = new StringBuilder();
        summary.Append($"### Packages of {version}, packed by CI from {commit}\n\n");
        summary.Append("| Package | Targets | Symbols | SBOM |\n|---|---|---|---|\n");
        foreach (var row in rows) summary.Append(row);
        summary.Append('\n');

        return Report.Finish(problems, summary.ToString(), options.GetValueOrDefault("summary"),
            "The packages are CI's `nupkg` artifact of this run (.github/workflows/dotnet.yml, the Pack job); nothing here is pushed until they are in order.");
    }

    private static Package Read(string path)
    {
        using var archive = ZipFile.OpenRead(path);

        var entry = archive.Entries.SingleOrDefault(candidate => !candidate.FullName.Contains('/') && candidate.FullName.EndsWith(".nuspec", StringComparison.OrdinalIgnoreCase))
                    ?? throw new InvalidDataException($"{Path.GetFileName(path)} holds no nuspec at its root.");
        XDocument nuspec;
        using (var stream = entry.Open()) nuspec = XDocument.Load(stream);

        // By local name: NuGet picks the nuspec's XML namespace by the features a package uses.
        var metadata = nuspec.Root?.Elements().FirstOrDefault(element => element.Name.LocalName == "metadata")
                       ?? throw new InvalidDataException($"{Path.GetFileName(path)}'s nuspec has no metadata.");
        string? Text(string name) => metadata.Elements().FirstOrDefault(element => element.Name.LocalName == name)?.Value.Trim();

        var id = Text("id") ?? "";
        var libraries = archive.Entries.Select(candidate => candidate.FullName.Split('/'))
                               .Where(parts => parts.Length >= 3 && parts[0] == "lib")
                               .ToList();

        return new Package(
            Id: id,
            Version: Text("version") ?? "",
            Commit: (string?)metadata.Elements().FirstOrDefault(element => element.Name.LocalName == "repository")?.Attribute("commit"),
            AssemblyTargets: [.. libraries.Where(parts => parts.Length == 3 && parts[2] == $"{id}.dll").Select(parts => parts[1]).Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.Ordinal)],
            LibraryTargets: [.. libraries.Select(parts => parts[1]).Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.Ordinal)],
            DependencyTargets:
            [
                .. metadata.Elements().Where(element => element.Name.LocalName == "dependencies")
                           .SelectMany(dependencies => dependencies.Elements().Where(element => element.Name.LocalName == "group"))
                           .Select(group => (string?)group.Attribute("targetFramework")).OfType<string>()
                           .Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.Ordinal)
            ]);
    }
}
