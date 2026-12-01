using System.Text.Json;

namespace CodoMetis.TypeKit.Conventions.Tests;

/// <summary>The repository as the convention tests see it: files on disk, found from the solution marker.</summary>
internal static class Repository
{
    private const string SolutionMarker = "CodoMetis.TypeKit.slnx";

    /// <summary>
    /// The repository root, found by walking up to the solution file, never by a positional
    /// <c>../../</c>: moving a project must not silently retarget a test.
    /// </summary>
    public static string Root { get; } = FindRoot();

    /// <summary>Every shipping project, discovered from <c>src/</c> so a new package needs no edit here.</summary>
    public static IReadOnlyList<string> ShippingProjects() =>
    [
        .. Directory.GetDirectories(Path.Combine(Root, "src"))
                    .Select(Path.GetFileName)
                    .OfType<string>()
                    .Where(name => File.Exists(Path.Combine(Root, "src", name, $"{name}.csproj")))
                    .Order(StringComparer.Ordinal)
    ];

    /// <summary>
    /// Every project file under <c>src/</c>, as its path from the root with forward slashes: the packages'
    /// own, which <see cref="ShippingProjects"/> names, and one nested in a package's folder, whose assembly
    /// ships inside that package (the code fixes). A rule about what a shipped assembly is built from reads
    /// these, since the nested project restores packages of its own.
    /// </summary>
    public static IReadOnlyList<string> ShippingProjectFiles() =>
    [
        .. Directory.EnumerateFiles(Path.Combine(Root, "src"), "*.csproj", SearchOption.AllDirectories)
                    .Select(file => Path.GetRelativePath(Root, file).Replace('\\', '/'))
                    .Where(file => !file.Split('/').Any(part => part is "bin" or "obj"))
                    .Order(StringComparer.Ordinal)
    ];

    /// <summary>
    /// Every package the project resolves, direct or transitive, once per target framework, each with the
    /// nuspec NuGet extracted for it, read from the project's restore output. A target is named as the
    /// assets file names it. The nuspec is looked up in every packages folder the restore used, and a
    /// package whose nuspec is in none throws: a rule that reads the nuspec must not pass on one it never read.
    /// </summary>
    public static IReadOnlyList<ResolvedPackage> ResolvedPackagesByTarget(string projectFile)
    {
        using var document = AssetsIn(Path.GetDirectoryName(Path.Combine(Root, projectFile))!);

        var folders   = document.RootElement.GetProperty("packageFolders").EnumerateObject().Select(folder => folder.Name).ToList();
        var libraries = document.RootElement.GetProperty("libraries");
        var packages  = new List<ResolvedPackage>();

        foreach (var target in document.RootElement.GetProperty("targets").EnumerateObject())
        {
            foreach (var library in target.Value.EnumerateObject().Where(library => library.Value.GetProperty("type").GetString() == "package"))
            {
                var entry  = libraries.GetProperty(library.Name);
                var path   = entry.GetProperty("path").GetString()!;
                var nuspec = entry.GetProperty("files").EnumerateArray().Select(file => file.GetString()!)
                                  .Single(file => !file.Contains('/') && file.EndsWith(".nuspec", StringComparison.OrdinalIgnoreCase));

                var directory = folders.Select(folder => Path.Combine(folder, path)).FirstOrDefault(candidate => File.Exists(Path.Combine(candidate, nuspec)))
                             ?? throw new InvalidOperationException(
                                    $"{projectFile} resolves {library.Name}, and its {nuspec} is in none of the packages folders the restore used " +
                                    $"({string.Join(", ", folders)}). Restore the solution again (`dotnet restore {SolutionMarker}`).");

                var name = library.Name.Split('/');
                packages.Add(new ResolvedPackage(target.Name, name[0], name[1], directory, Path.Combine(directory, nuspec)));
            }
        }

        return packages;
    }

    /// <summary>
    /// The ids of every package the project resolves, direct or transitive, read from its restore
    /// output. The assets file is what NuGet actually resolved, so a dependency that arrives
    /// transitively is seen as well as a direct one.
    /// </summary>
    public static IReadOnlyList<string> ResolvedPackages(string project)
    {
        using var document = Assets(project);

        return
        [
            .. document.RootElement.GetProperty("libraries")
                       .EnumerateObject()
                       .Where(library => library.Value.GetProperty("type").GetString() == "package")
                       .Select(library => library.Name.Split('/')[0])
                       .Order(StringComparer.OrdinalIgnoreCase)
        ];
    }

    /// <summary>
    /// The packages the project references directly and hands to no consumer, read from its restore
    /// output: those restore records as <c>suppressParent: All</c>, for which pack writes no
    /// dependency. That covers a <c>PrivateAssets="all"</c> written in the project file and a
    /// reference the SDK adds on its own (<c>AutoReferenced</c>), such as the ILLink tasks
    /// <c>IsAotCompatible</c> brings, which no project file names.
    /// </summary>
    public static IReadOnlyList<(string Id, bool AutoReferenced)> BuildOnlyPackages(string project)
    {
        using var document = Assets(project);

        var packages = new List<(string Id, bool AutoReferenced)>();

        foreach (var framework in document.RootElement.GetProperty("project").GetProperty("frameworks").EnumerateObject())
        {
            if (!framework.Value.TryGetProperty("dependencies", out var dependencies)) continue;

            foreach (var dependency in dependencies.EnumerateObject())
            {
                var suppressed = dependency.Value.TryGetProperty("suppressParent", out var suppressParent)
                              && string.Equals(suppressParent.GetString()?.Trim(), "All", StringComparison.OrdinalIgnoreCase);
                if (!suppressed) continue;

                var autoReferenced = dependency.Value.TryGetProperty("autoReferenced", out var flag) && flag.ValueKind == JsonValueKind.True;
                packages.Add((dependency.Name, autoReferenced));
            }
        }

        return packages;
    }

    private static JsonDocument Assets(string project) => AssetsIn(Path.Combine(Root, "src", project));

    private static JsonDocument AssetsIn(string projectDirectory)
    {
        var assets = Path.Combine(projectDirectory, "obj", "project.assets.json");

        if (!File.Exists(assets))
            throw new InvalidOperationException(
                $"{assets} does not exist. The build of this test project restores the shipping projects (its RestoreShippingProjects target); " +
                $"a run with --no-build skips it, so restore the solution first (`dotnet restore {SolutionMarker}`).");

        return JsonDocument.Parse(File.ReadAllText(assets));
    }

    private static string FindRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, SolutionMarker))) return directory.FullName;
        }

        throw new InvalidOperationException($"No {SolutionMarker} above {AppContext.BaseDirectory}.");
    }
}

/// <summary>A package a project resolves for one target framework, and where NuGet extracted it.</summary>
internal sealed record ResolvedPackage(string Target, string Id, string Version, string Directory, string Nuspec);
