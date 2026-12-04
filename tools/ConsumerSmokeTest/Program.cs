// End-to-end check of the path a consumer of the *packages* takes, which nothing else in the suite
// covers.
//
// Every other layer references the projects directly, and a ProjectReference hides exactly what
// breaks for a package consumer: a nuspec that forgets a dependency, an analyzer that never reaches
// the consumer's compiler, a fabric that weaves in this repository and not in a project that gets
// the generators transitively, a satellite that works through a project reference and not through
// the assembly a consumer restores. Each of those packs cleanly and restores cleanly.
//
// So this packs the packages, restores them into throwaway projects created *outside* the
// repository (inside it, Directory.Build.props would apply and they would stop resembling anything a
// consumer builds), compiles real code against them, runs it, and asserts on what it prints, on the
// diagnostics the build reports, and on the resolved package graph. Never on the exit code alone.
//
// Eight consumers, their sources under Consumers/:
//   core     references only CodoMetis.TypeKit: Option and Result work, no Metalama arrives, and
//            CMTK0001 and CMTK0002 fire (design/analyzers.md).
//   layered  a domain library references CodoMetis.TypeKit.Generators, and an app reaches everything
//            only through that library: the app uses the generated members, the transitive fabric
//            generates a value object the app declares itself, and CMTK0001 fires in the app, in the
//            domain library, and in a Razor component of a third project; CMTK0011 and CMTK0013 in
//            the domain library, on code Metalama wove.
//   host     a web host with both satellites: EF Core maps the value objects and translates .Value,
//            and the OpenAPI document describes them.
//   aot      the same ground published with Native AOT (design/native-aot.md): no trim or AOT warning
//            from a package or from the code woven into the consumer, and the native binary does
//            what the JIT build does. On net10.0.
//   walkthrough  the orders service docs/walkthrough.md follows, on all four packages a web service uses: every
//            answer, log line and SQL statement the page states in a comment is what it gives, read from the page
//            (WalkthroughPage.cs).
//   net11    a web application on net11.0 with Microsoft.AspNetCore.OpenApi 11 and EF Core 11, in both layouts: a
//            host that reaches the generators through a domain library, and one project with everything. The
//            OpenAPI package's source generator is the newest analyzer a consumer loads, and it comes from NuGet,
//            so no installed SDK has an older one to fall back to: a Generators package whose Metalama compiles
//            with an older Roslyn fails these builds with LAMA0625 (issue 275), whatever SDKs the machine has. A
//            third project, a woven console with the test assertions, checks a union error's case through the
//            Testing package's net11.0 asset (issue 210). And a
//            woven class library at C# 15 whose build must fail with CMTK0010 at a type that is no union or no closed
//            class, and only there (decision 142).
//   aot11    aot on net11.0, with OpenAPI 11, EF Core 11 and its `dotnet ef`: the Native AOT run of the second target
//            (design/adr/0136). Each of the two is held to the asset its restore chose and to the runtime its
//            binaries say they are.
//   floors   the net11.0 application the satellites' higher floors reach, which still references OpenAPI 10 and EF
//            Core 10: what its restore says, which is NU1605 only for a package it references itself, what happens
//            where the restore says nothing, and both ways out the changelog names, built and run. The second is on
//            the published 2.3.1 packages.
//
// Every web consumer's build is also read for LAMA0617, the warning Metalama gives when it replaces an analyzer of
// the SDK by one from an older SDK installed beside it. Where SDK 11 is the only SDK there is nothing to replace
// it with, and the same build fails with LAMA0625. A runner has several SDKs, so the warning is what it can see.
//
// --sdk-alone is the run for a .NET installation that holds one SDK and nothing beside it, which is where that
// search has nothing to find (design/adr/0135-a-lane-whose-net-installation-holds-one-sdk.md). It refuses any other
// installation, shows that this one is alone as Metalama searches it (the control: a web project on the published
// 2.3.1 packages, on Metalama 2026.1, fails with LAMA0625 naming the one SDK), and then builds the consumers Metalama
// compiles: layered, host, walkthrough and net11. A consumer runs where the installation has every shared framework
// of its target, so net11 is built and run and the net10.0 web consumers are built: SDK 11 brings no .NET 10
// runtime. CI's job has the .NET 10 base runtime, which actions/setup-dotnet installs beside the SDK, and no ASP.NET
// Core 10, so layered runs there and host and walkthrough do not; their runs are the runs without --sdk-alone. core
// has no Metalama, and aot stops there at `dotnet ef` 10, after its web application is published and run as native
// code; neither is part of it, and neither are aot11 and floors, whose subjects are the publish and the restore.
//
// Native AOT needs the platform linker: clang (and zlib on Linux), which the workflows install, or
// MSVC's C++ build tools on Windows.
//
// Usage: dotnet tools/ConsumerSmokeTest/bin/Release/net10.0/consumer-smoke-test.dll [feed-directory] [--only <consumer>] [--sdk-alone]
//   With no argument the packages are packed fresh. Pass a directory of existing .nupkg files (the
//   release workflow passes its pack output) to test exactly the artifacts being shipped. --only runs one
//   consumer, for a local check: CI runs them all.
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Text;
using System.Text.RegularExpressions;

Console.Out.NewLine = "\n";
var root = SourceFingerprint.FindRoot();
if (SourceFingerprint.Difference(root) is { } stale)
{
    Console.Error.WriteLine($"consumer-smoke-test: this dll was built from other sources than the checkout holds ({stale}). Run `{SourceFingerprint.RebuildCommand}`.");
    return SourceFingerprint.StaleExitCode;
}
string? only = null;
var alone = false;
var usage = false;
var positional = new List<string>();
for (var i = 0; i < args.Length; i++)
{
    if (args[i] == "--sdk-alone" && !alone) alone = true;
    else if (args[i] == "--only" && only is null && i + 1 < args.Length) only = args[++i];
    else if (args[i].StartsWith("--", StringComparison.Ordinal)) usage = true;
    else positional.Add(args[i]);
}
if (usage || positional.Count > 1 || (only is not null && !(alone ? ConsumerSmokeTest.Smoke.Woven : ConsumerSmokeTest.Smoke.Consumers).Contains(only)))
{
    Console.Error.WriteLine($"Usage: consumer-smoke-test.dll [feed-directory] [--only {string.Join('|', ConsumerSmokeTest.Smoke.Consumers)}] [--sdk-alone]");
    Console.Error.WriteLine($"       --sdk-alone runs {string.Join(", ", ConsumerSmokeTest.Smoke.Woven)}, and --only one of them.");
    return 2;
}
return new ConsumerSmokeTest.Smoke(root!, positional.FirstOrDefault(), only, alone).Run();

namespace ConsumerSmokeTest
{
    /// <summary>A command that failed where it had to succeed, or the reverse: the run stops, as the script's <c>set -e</c> did.</summary>
    internal sealed class Stop : Exception;

    internal sealed partial class Smoke(string repoRoot, string? givenFeed, string? only, bool alone)
    {
        /// <summary>The consumers, in the order they run.</summary>
        internal static readonly string[] Consumers = ["core", "layered", "host", "aot", "walkthrough", "net11", "aot11", "floors"];

        /// <summary>The consumers Metalama compiles, with no Native AOT publish and no restore that must fail: what --sdk-alone runs.</summary>
        internal static readonly string[] Woven = ["layered", "host", "walkthrough", "net11"];

        /// <summary>The target every package has an asset for, and every consumer's but those named for the other.</summary>
        private const string LowFramework = "net10.0";

        /// <summary>The target the EF Core and ASP.NET Core packages have a second asset for, on the 11 line of each.</summary>
        private const string HighFramework = "net11.0";

        /// <summary>
        /// The last version before 2.4.0, as nuget.org has it: on Metalama 2026.1, which is the control of --sdk-alone,
        /// and with one asset per package, which is the line `floors` stays on.
        /// </summary>
        private const string PublishedVersion = "2.3.1";

        private readonly DirectoryInfo _created = Directory.CreateTempSubdirectory("consumer-smoke-test-");
        private DirectoryInfo? _published;
        private string Work => _created.FullName;
        private string _sdk = "";
        private List<string> _runtimes = [];
        private readonly List<string> _ran = [];
        private readonly List<string> _notRun = [];
        private string _cwd = "";
        private string _dotnet = "dotnet";
        private string _version = "";
        private bool _failed;

        public int Run()
        {
            try
            {
                Main();
                if (_failed)
                {
                    Console.WriteLine();
                    Console.WriteLine("consumer smoke test FAILED");
                    return 1;
                }
                Console.WriteLine();
                Console.WriteLine(alone
                    ? $"consumer smoke test passed ({_version}; SDK {_sdk} alone in its installation; built and run: {List(_ran)}; built, not run: {List(_notRun)})"
                    : $"consumer smoke test passed ({_version})");
                return 0;
            }
            catch (Stop)
            {
                return 1;
            }
            finally
            {
                foreach (var directory in (DirectoryInfo?[])[_created, _published])
                {
                    try { directory?.Delete(recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
                }
            }
        }

        private void Main()
        {
            // A private package cache, and not an optimisation to skip.
            //
            // NuGet resolves id+version from the global packages folder before it looks at any source, so with
            // the version held at the next release a locally built package is shadowed by whatever that version
            // was restored as before, including one published on nuget.org. The test then reports on a package
            // that has nothing to do with the working tree. A sibling repository's smoke test passed a
            // deliberately sabotaged build that way.
            Environment.SetEnvironmentVariable("NUGET_PACKAGES", Path.Combine(Work, "packages"));
            _cwd = repoRoot;

            // Every dotnet below, the consumers' too, is the one that satisfies global.json: the installer's when
            // the one first on PATH cannot (Homebrew's on macOS), as the verdict tool does (design/adr/0105). Started
            // by its full path: .NET looks for a bare `dotnet` beside the running host before it reads PATH.
            var (dotnet, dotnetDirectory) = Dotnet.For(repoRoot);
            _dotnet = dotnet;
            if (dotnetDirectory is not null)
            {
                Environment.SetEnvironmentVariable("PATH", dotnetDirectory + Path.PathSeparator + Environment.GetEnvironmentVariable("PATH"));
                Environment.SetEnvironmentVariable("DOTNET_ROOT", dotnetDirectory);
                Console.WriteLine($"note: the dotnet on PATH cannot satisfy global.json; using {dotnet}");
            }
            if (alone) Installation(dotnetDirectory);

            _version = Run("dotnet", "msbuild", Path.Combine(repoRoot, "src", "CodoMetis.TypeKit", "CodoMetis.TypeKit.csproj"), "-getProperty:Version").Trim();

            // Every shipping project is a package, discovered from src/ as the release workflow does, so a new
            // package is held to "it is in the feed" without an edit here.
            var packages = Directory.GetDirectories(Path.Combine(repoRoot, "src"))
                                    .Select(Path.GetFileName).OfType<string>()
                                    .Where(id => File.Exists(Path.Combine(repoRoot, "src", id, $"{id}.csproj")))
                                    .Order(StringComparer.Ordinal)
                                    .ToList();

            string feed;
            if (string.IsNullOrEmpty(givenFeed))
            {
                feed = Path.Combine(Work, "feed");
                Console.WriteLine($"==> Packing {_version}");
                Run("dotnet", "build", Path.Combine(repoRoot, "CodoMetis.TypeKit.slnx"), "-c", "Release", "--verbosity", "quiet");
                Run("dotnet", "pack", Path.Combine(repoRoot, "CodoMetis.TypeKit.slnx"), "-c", "Release", "--no-build", "-o", feed, "--verbosity", "quiet");
            }
            else
            {
                feed = Path.GetFullPath(givenFeed);
                if (!Directory.Exists(feed))
                {
                    Console.WriteLine($"FAILED: {givenFeed} is not a directory");
                    throw new Stop();
                }
                Console.WriteLine($"==> Using existing feed: {feed}");
            }

            foreach (var id in packages)
            {
                if (!File.Exists(Path.Combine(feed, $"{id}.{_version}.nupkg")))
                {
                    Console.WriteLine($"FAILED: {id}.{_version}.nupkg is not in {feed}");
                    throw new Stop();
                }
            }
            Console.WriteLine($"    {packages.Count} packages: {string.Join(' ', packages)}");

            // One configuration for every consumer, at the top of the work directory, where NuGet and the SDK
            // find it from each project below.
            //
            // Source mapping, not just source ordering: this repository's ids must come from the local feed and
            // nowhere else, because a version on nuget.org satisfying the restore would mean testing something
            // unrelated to the working tree. Everything else (Metalama, EF Core, ASP.NET) has to come from
            // nuget.org, so restricting the whole restore to the local feed is not an option either: that fails
            // with NU1101 on the transitive dependencies. <clear/> drops any machine-level sources.
            //
            // The repository's global.json comes along, so the consumers build on the SDK band the packages were
            // built and tested with, also on a CI runner that carries several SDKs.
            File.WriteAllText(Path.Combine(Work, "nuget.config"), $"""
                <?xml version="1.0" encoding="utf-8"?>
                <configuration>
                  <packageSources>
                    <clear />
                    <add key="local" value="{System.Security.SecurityElement.Escape(feed)}" />
                    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
                  </packageSources>
                  <packageSourceMapping>
                    <packageSource key="local">
                      <package pattern="CodoMetis.TypeKit*" />
                    </packageSource>
                    <packageSource key="nuget.org">
                      <package pattern="*" />
                    </packageSource>
                  </packageSourceMapping>
                </configuration>

                """);
            File.Copy(Path.Combine(repoRoot, "global.json"), Path.Combine(Work, "global.json"));

            if (alone) Control();

            // host builds on layered's Domain project, so it brings layered along.
            if (Selected("core")) Core();
            if (Selected("layered") || only == "host") Layered();
            if (Selected("host")) Host();
            if (Selected("aot")) Aot("aot", LowFramework);
            if (Selected("walkthrough")) Walkthrough();
            if (Selected("net11")) Net11();
            if (Selected("aot11")) Aot("aot11", HighFramework);
            if (Selected("floors")) Floors();
        }

        private bool Selected(string consumer) => only is null ? !alone || Woven.Contains(consumer) : only == consumer;

        // ── sdk-alone: the installation, and the control that shows it is alone ────────────────────────
        //
        // The lane chooses the installation: the workflow gives setup-dotnet a directory of its own, since a hosted
        // runner's default one holds several SDKs. This reads what that made and refuses anything but one SDK, so an
        // image or an action that starts putting SDKs side by side fails the lane, and never turns it into a second
        // run of the Consumer job.

        private void Installation(string? fallback)
        {
            Console.WriteLine("==> sdk-alone: the .NET installation");
            if (fallback is not null)
            {
                Console.WriteLine($"FAILED: --sdk-alone measures the installation of the dotnet on PATH, which cannot satisfy global.json; {fallback} is another one");
                throw new Stop();
            }
            var sdks = SplitLines(Run("dotnet", "--list-sdks")).ToList();
            _runtimes = [.. SplitLines(Run("dotnet", "--list-runtimes"))];
            foreach (var sdk in sdks) Console.WriteLine($"    SDK      {sdk}");
            foreach (var runtime in _runtimes) Console.WriteLine($"    runtime  {runtime}");
            if (sdks.Count != 1)
            {
                Console.WriteLine($"FAILED: --sdk-alone needs a .NET installation that holds one SDK, and this one holds {sdks.Count}");
                throw new Stop();
            }
            _sdk = sdks[0].Split(' ')[0];
        }

        // `dotnet --list-sdks` is what the host finds; what decides a build is what Metalama's search finds, which
        // nothing documents. So the control asks Metalama: a web project on the published 2.3.1 packages, whose
        // Metalama 2026.1 compiles with an older Roslyn than SDK 11's Razor compiler needs. Beside an older SDK it
        // builds, with LAMA0617 for the Razor compiler it took from there; alone it fails with LAMA0625, which lists
        // the SDKs the search found (KB-066). A control that builds says the lane below could not show the failure
        // it exists for. Created as a consumer creates it, outside the work directory: its packages are nuget.org's.
        private void Control()
        {
            Console.WriteLine($"==> sdk-alone: the control, a web project on the published {PublishedVersion} packages (Metalama 2026.1)");
            _cwd = Path.Combine(Published(), "web");
            Directory.CreateDirectory(_cwd);
            Run("dotnet", "new", "web", "--no-restore", "--output", ".");
            Run("dotnet", "add", "package", "CodoMetis.TypeKit.Generators", "--version", PublishedVersion);

            var (code, output) = Exec("dotnet", ["build"]);
            Save("control.build", output);
            if (code == 0)
            {
                Console.WriteLine($"FAILED: the control built. Metalama 2026.1 builds a web project on SDK {_sdk} only with an analyzer from an older SDK, so its search found one, and no build below could fail the way this run is for:");
                foreach (var line in SplitLines(output).Where(line => line.Contains("LAMA", StringComparison.Ordinal)).Distinct(StringComparer.Ordinal).Take(10)) Console.WriteLine("    " + line);
                throw new Stop();
            }
            AssertContains("error LAMA0625: Analyzer 'Microsoft.CodeAnalysis.Razor.Compiler.dll'", "control.build", "the control fails with LAMA0625 for the SDK's Razor compiler");
            AssertContains($"Installed SDKs found: {_sdk}.", "control.build", $"and Metalama's search found SDK {_sdk} and no other");
        }

        // Where a consumer of the published packages is created: a directory of its own, outside the work directory,
        // whose configuration maps this repository's ids to the local feed. Here they come from nuget.org.
        private string Published()
        {
            if (_published is not null) return _published.FullName;
            _published = Directory.CreateTempSubdirectory("consumer-smoke-test-published-");
            File.WriteAllText(Path.Combine(_published.FullName, "nuget.config"), """
                <?xml version="1.0" encoding="utf-8"?>
                <configuration>
                  <packageSources>
                    <clear />
                    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
                  </packageSources>
                </configuration>

                """);
            File.Copy(Path.Combine(repoRoot, "global.json"), Path.Combine(_published.FullName, "global.json"));
            return _published.FullName;
        }

        // The shared frameworks a project is started on: every one on the first, a web project on both.
        private static readonly string[] BaseRuntime = ["Microsoft.NETCore.App"];
        private static readonly string[] WebRuntime = ["Microsoft.NETCore.App", "Microsoft.AspNetCore.App"];

        // The first of the shared frameworks a project of this target needs that the installation lacks, or null.
        // Each is asked for by name: actions/setup-dotnet puts the LTS release's base runtime beside the SDK it
        // installs and not its ASP.NET Core, so an installation can start a net10.0 console and no net10.0 web
        // application (KB-068). Every run but --sdk-alone's needs the installation to have them all.
        private string? MissingRuntime(string framework, string[] sharedFrameworks)
        {
            if (!alone) return null;
            var major = framework["net".Length..].Split('.')[0];
            return sharedFrameworks.FirstOrDefault(name => !_runtimes.Any(runtime => runtime.StartsWith($"{name} {major}.", StringComparison.Ordinal)));
        }

        // Runs the project in the current directory and keeps what it printed as {consumer}.out. Under --sdk-alone a
        // project the installation lacks a shared framework for is built and not run. It is not run on the newer
        // runtime either: DOTNET_ROLL_FORWARD would start a net10.0 application on ASP.NET Core 11, which answers
        // differently (KB-061, KB-062), and no consumer deploys that.
        private bool RunBuilt(string consumer, string[] sharedFrameworks, string framework = LowFramework)
        {
            if (MissingRuntime(framework, sharedFrameworks) is { } missing)
            {
                Console.WriteLine($"    built, not run: the installation has no {missing} for {framework}");
                _notRun.Add(consumer);
                return false;
            }
            Save($"{consumer}.out", Run("dotnet", "run", "--no-build", "--no-launch-profile"));
            Print($"{consumer}.out");
            _ran.Add(consumer);
            return true;
        }

        private static string List(List<string> consumers) => consumers.Count == 0 ? "none" : string.Join(", ", consumers);

        // ── core: the base package alone ───────────────────────────────────────────────────────────────

        private void Core()
        {
            Console.WriteLine("==> core: only CodoMetis.TypeKit, and its test assertions");
            NewProject("console", "core", "CodoMetis.TypeKit", "CodoMetis.TypeKit.Testing");
            Write("Program.cs", "core/Program.cs");

            Run("dotnet", "build");
            ListPackages("core.packages");
            Save("core.out", Run("dotnet", "run", "--no-build", "--no-launch-profile"));
            Print("core.out");

            Console.WriteLine("==> core: asserting");
            AssertContains("> CodoMetis.TypeKit ", "core.packages", "the base package resolved from the feed");
            AssertContains("> CodoMetis.TypeKit.Analyzers ", "core.packages", "the analyzer package arrived with it");
            AssertContains("> CodoMetis.TypeKit.Testing ", "core.packages", "the test assertions resolved from the feed");
            AssertNotContains("Metalama", "core.packages", "no Metalama in the graph of a base-only consumer");
            AssertVersions("core.packages");
            AssertContains("some=Some 3", "core.out", "Option.Some matches its value");
            AssertContains("none=None", "core.out", "Option.None matches none");
            AssertNotContains("424242", "core.out", "an Option's ToString never prints its content");
            AssertContains("ok=Ok 5", "core.out", "a bare value converts to a successful Result");
            AssertContains("refused=Error nope", "core.out", "Result.Error converts to a failed Result");
            AssertContains("uninitialized=throws", "core.out", "a default Result throws rather than picking a branch");
            AssertContains("cancelled=Ok/Error gone", "core.out", "Result<TError> converts from the success marker and a bare error");
            AssertContains("asserted=3/nope", "core.out", "the assertions hand back the value and the error");
            AssertContains("assertion-failed=Expected an error, but the Result<Int32, String> is a success (its value is not printed).", "core.out", "a failed assertion says what the outcome was");

            // The analyzers run in the consumer's compiler. Three rules at once: a default Option, a value
            // object declared in a project that has no generator to implement it, and a fault of one type twice,
            // whose [Distinct] parameters the analyzer reads from the package's metadata; and one breach of each
            // kind a type parameter can demand of its argument, declared in the consumer itself.
            Write("Guard.cs", "core/Guard.cs");
            Save("core.guard", RunFailing("dotnet", "build", "--no-incremental"));
            AssertContains("CMTK0001", "core.guard", "CMTK0001 fires for default(Option<int>) in a base-only consumer");
            AssertContains("CMTK0002", "core.guard", "CMTK0002 fires for a value object with no generator");
            AssertContains("error CMTK0010: 'DayOfWeek', the type argument for 'T2' of 'Fault<T1, T2>', is the same type as the argument for 'T1'", "core.guard", "CMTK0010 fires for a fault of one type twice, from the attribute in the package's metadata");
            AssertContains("error CMTK0010: 'string', the type argument for 'T' of 'Proxy<T>', is not an interface", "core.guard", "CMTK0010 fires for [Interface]");
            AssertContains("error CMTK0010: 'string', the type argument for 'T' of 'Derivable<T>', is not a class that can be derived from", "core.guard", "CMTK0010 fires for [Unsealed]");
            AssertContains("error CMTK0010: 'Guid', the type argument for 'T' of 'Keyed<T>', is not a value object (IValue<T>)", "core.guard", "CMTK0010 fires for [ValueObject]");
            AssertContains("error CMTK0010: 'DayOfWeek', the type argument for 'T' of 'Named<T>', is not a closed set (IClosedSet<TSelf>)", "core.guard", "CMTK0010 fires for [ClosedSet]");
            AssertContains("error CMTK0010: 'DayOfWeek', the type argument for 'T' of 'Flagged<T>', is not an enum marked [Flags]", "core.guard", "CMTK0010 fires for [FlagsEnum]");
            AssertContains("error CMTK0010: 'Cursor', the type argument for 'T' of 'Pinned<T>', is not a readonly struct", "core.guard", "CMTK0010 fires for [ReadOnlyStruct]");
            AssertContains("error CMTK0010: 'Cursor', the type argument for 'TRight' of 'Apart<TLeft, TRight>', derives from, implements, boxes to or is a base of 'object', the type argument for 'TLeft'", "core.guard", "CMTK0010 fires for [Unrelated]");
            Delete("Guard.cs");
        }

        // ── layered: the generators in a domain library, an app that reaches them through it ───────────

        private void Layered()
        {
            Console.WriteLine("==> layered: Domain references CodoMetis.TypeKit.Generators");
            NewProject("classlib", "layered/Domain", "CodoMetis.TypeKit.Generators");
            Write("Shop.cs", "layered/Domain/Shop.cs");

            Console.WriteLine("==> layered: App references only Domain, and logs with Serilog");
            NewProject("console", "layered/App", "CodoMetis.TypeKit.Serilog");
            Run("dotnet", "add", "reference", "../Domain/Domain.csproj");
            Write("Program.cs", "layered/App/Program.cs");

            Run("dotnet", "build");
            ListPackages("layered.packages");
            var ran = RunBuilt("layered", BaseRuntime);

            Console.WriteLine("==> layered: asserting");
            AssertContains("> CodoMetis.TypeKit.Generators ", "layered.packages", "the generators reach the app through Domain");
            AssertContains("> CodoMetis.TypeKit.Analyzers ", "layered.packages", "so do the analyzers");
            AssertContains("> CodoMetis.TypeKit.Serilog ", "layered.packages", "the Serilog satellite resolved from the feed");
            AssertVersions("layered.packages");
            if (ran)
            {
                AssertContains("guid-version=7", "layered.out", "OrderId.New() is a version 7 Guid");
                AssertContains("""json={"Code":"ABC","Quantity":3}""", "layered.out", "value objects serialize as the value they wrap");
                AssertContains("tryfrom=refused", "layered.out", "TryFrom applies Create");
                AssertContains("json-read=refused, names the rule: True", "layered.out", "the generated JSON converter applies Create");
                AssertContains("parsed=42", "layered.out", "the generated Parse");
                AssertContains("local=X-1", "layered.out", "the transitive fabric generates a value object the app declares");
                AssertContains("""serilog=Held { Secret: "***", Quantity: "3" }""", "layered.out", "Serilog logs value objects as what they print");
                AssertNotContains("hunter2", "layered.out", "a masked value object is never logged through its Value");
            }

            Write("Guard.cs", "layered/App/Guard.cs");
            Save("layered.guard", RunFailing("dotnet", "build", "--no-incremental"));
            AssertContains("CMTK0001", "layered.guard", "CMTK0001 fires in a project that reaches the package only through another");
            AssertNotContains("CMTK0002", "layered.guard", "no CMTK0002 where the generators arrive transitively");
            Delete("Guard.cs");

            // Metalama compiles every project that reaches the generators, and runs source generators after its
            // transformation, so an analyzer it is not told about sees neither a component's generated C# nor
            // the members the aspects add. The analyzer package's buildTransitive props tells it. Without them,
            // both builds below succeed: measured 2026-09-28.
            Console.WriteLine("==> layered: the rules run on the code Metalama transformed");
            _cwd = Path.Combine(Work, "layered", "Domain");
            Write("Guard.cs", "layered/Domain/Guard.cs");
            Save("layered.declaring", Lines(RunFailing("dotnet", "build", "--no-incremental"), "Guard.cs("));
            AssertContains("error CMTK0001", "layered.declaring", "CMTK0001 fires in the declaring project for a local typed by a generated member");
            AssertContains("error CMTK0013: 'Swapped.Open' is written outside its declaration", "layered.declaring", "CMTK0013 fires in the declaring project for a member assigned in a woven set's static constructor");
            AssertContains("error CMTK0011", "layered.declaring", "CMTK0011 fires for a type without the constructor its interface requires");
            Delete("Guard.cs");

            // By hand: the razorclasslib template takes no --framework.
            _cwd = Path.Combine(Work, "layered", "Components");
            Directory.CreateDirectory(_cwd);
            Write("Components.csproj", "layered/Components/Components.csproj");
            Write("Probe.razor", "layered/Components/Probe.razor");
            Save("layered.razor", Lines(RunFailing("dotnet", "build", "--no-incremental"), "Probe.razor("));
            AssertContains("error CMTK0001", "layered.razor", "CMTK0001 fires in a Razor component of a project that reaches the generators");
        }

        // ── host: both satellites, from packages ───────────────────────────────────────────────────────

        private void Host()
        {
            Console.WriteLine("==> host: EF Core and OpenAPI satellites");
            NewProject("web", "host", "CodoMetis.TypeKit.EntityFrameworkCore", "CodoMetis.TypeKit.AspNetCore");
            // Third-party packages at the versions the satellites are built against, read from central
            // management. Microsoft.AspNetCore.OpenApi is referenced directly, as the package README says: it
            // enables its source generator's interceptors in build/, which NuGet imports for a direct reference
            // only, and a host that gets it only through the satellite fails with CS9137.
            Run("dotnet", "add", "package", "Microsoft.EntityFrameworkCore.Sqlite", "--version", CentralVersion("Microsoft.EntityFrameworkCore.Relational"));
            Run("dotnet", "add", "package", "Microsoft.AspNetCore.OpenApi", "--version", CentralVersion("Microsoft.AspNetCore.OpenApi"));
            Run("dotnet", "add", "reference", "../layered/Domain/Domain.csproj");
            Write("Program.cs", "host/Program.cs");

            Save("host.build", Run("dotnet", "build"));
            ListPackages("host.packages");
            var ran = RunBuilt("host", WebRuntime);

            Console.WriteLine("==> host: asserting");
            AssertNoBorrowedAnalyzer("host.build");
            AssertContains("> CodoMetis.TypeKit.EntityFrameworkCore ", "host.packages", "the EF Core satellite resolved from the feed");
            AssertContains("> CodoMetis.TypeKit.AspNetCore ", "host.packages", "the OpenAPI satellite resolved from the feed");
            AssertVersions("host.packages");
            if (!ran) return;
            AssertContains("""openapi-component={"type":"string","format":"uuid"}""", "host.out", "OrderId is a uuid component in the document");
            AssertContains("""openapi-parameter={"type":"string","format":"uuid"}""", "host.out", "the route parameter is a uuid");
            AssertContains("""openapi-items={"$ref":"#/components/schemas/Quantity"}""", "host.out", "a list of value objects keeps its items");
            AssertContains("bound=200", "host.out", "a route parameter binds through the generated TryParse");
            AssertContains("malformed=400", "host.out", "a malformed route parameter is a 400");
            AssertContains("\"o\".\"Code\" LIKE", "host.out", ".Value in a query translates to the bare column");
            AssertContains("found=ABC:2", "host.out", "value objects round-trip through the database");
        }

        // ── aot: the packages under Native AOT ─────────────────────────────────────────────────────────
        //
        // The packages build with the trim and AOT analyzers on, but those cannot see the code the
        // generators weave into a consumer, and they cannot tell that a run-time path still works. Under
        // Native AOT an interface nothing uses is removed from a type, and reflection over it finds nothing:
        // that is how the OpenAPI satellite once described every value object as {} with no warning at any
        // build (design/native-aot.md). So this publishes a consumer with PublishAot, reads the publish warnings,
        // and runs the native binary.
        //
        // The value objects live in namespace Shop, so a warning about woven code names Shop.; a warning in
        // a package names CodoMetis. TrimmerSingleWarn=false keeps the packages' warnings itemised instead of
        // folded into one line per assembly. EF Core's own warnings (its DbContext constructor requires
        // dynamic code) name neither and are EF's to fix.

        private void Aot(string consumer, string framework)
        {
            Console.WriteLine($"==> {consumer}: the packages published with Native AOT, on {framework}");
            if (!OperatingSystem.IsWindows() && OnPath("clang") is null)
            {
                Console.WriteLine("FAILED: Native AOT needs clang on PATH (and zlib on Linux)");
                throw new Stop();
            }

            NewProject(framework, "classlib", $"{consumer}/Domain", ["CodoMetis.TypeKit.Generators"]);
            Run("dotnet", "add", "package", "NodaTime", "--version", CentralVersion("NodaTime"));
            Write("Shop.cs", "aot/Domain/Shop.cs");

            // Two applications: JSON and OpenAPI in a web app, EF Core in a console app of its own, the way its
            // compiled model is generated.
            //
            // What a run cannot see: anything that uses IValueObject<,> (the EF satellite's converter, or the
            // generated [GeneratedValueObject<,>] through its constraint) makes the trimmer keep that interface
            // on every value object, so a GetInterfaces() lookup passes here as well (measured). Before the
            // attribute existed it found nothing, and the OpenAPI assertions below failed. That lookup is kept
            // out by the analyzers, whose IL2070 fails the packages' build, and by AGENTS.md.
            File.WriteAllText(Path.Combine(Work, $"{consumer}.warnings"), "");
            File.WriteAllText(Path.Combine(Work, $"{consumer}.out"), "");

            // JSON and OpenAPI.
            AotProject(framework, "web", $"{consumer}/Web", "CodoMetis.TypeKit.AspNetCore");
            Run("dotnet", "add", "package", "Microsoft.AspNetCore.OpenApi", "--version", VersionOn(framework, "Microsoft.AspNetCore.OpenApi"));
            Write("Program.cs", "aot/Web/Program.cs");
            ListPackages($"{consumer}.packages");
            AotPublishAndRun(consumer, "Web");
            Save($"{consumer}.assets", File.ReadAllText(Path.Combine(_cwd, "obj", "project.assets.json")));

            // EF Core: a compiled model and precompiled queries, generated before publishing, which is how EF
            // runs under Native AOT at all. The id query maps its value-object parameter at run time.
            AotProject(framework, "console", $"{consumer}/Data", "CodoMetis.TypeKit.EntityFrameworkCore");
            var ef = VersionOn(framework, "Microsoft.EntityFrameworkCore.Relational");
            Run("dotnet", "add", "package", "Microsoft.EntityFrameworkCore.Sqlite", "--version", ef);
            Run("dotnet", "add", "package", "Microsoft.EntityFrameworkCore.Design", "--version", ef);
            Write("Program.cs", "aot/Data/Program.cs");
            // The tool in a directory of the consumer's, not in a manifest. A manifest's tool is found through the
            // resolver cache in the user's profile, which keeps a row per version with the path of the tool's dll
            // and never replaces one: this run's package cache is deleted with it, so on the next run `dotnet ef`
            // read a row that named a file long gone, and failed with "Run dotnet tool restore" (issue 297).
            var tools = Path.Combine(Work, consumer, "tools");
            Run("dotnet", "tool", "install", "dotnet-ef", "--version", ef, "--tool-path", tools);
            Run(Path.Combine(tools, OperatingSystem.IsWindows() ? "dotnet-ef.exe" : "dotnet-ef"), "dbcontext", "optimize", "--precompile-queries", "--nativeaot");
            ListPackages($"{consumer}.data.packages");
            AotPublishAndRun(consumer, "Data");
            Save($"{consumer}.data.assets", File.ReadAllText(Path.Combine(_cwd, "obj", "project.assets.json")));
            Print($"{consumer}.out");

            Console.WriteLine($"==> {consumer}: asserting");
            AssertVersions($"{consumer}.packages");
            AssertVersions($"{consumer}.data.packages");
            // Which target was published: the asset the restore chose (a key in the assets file, as in net11), and
            // the runtime each native binary says it is.
            var other = framework == LowFramework ? HighFramework : LowFramework;
            var runtime = framework["net".Length..].Split('.')[0];
            foreach (var (assets, satellite, binary) in ((string, string, string)[])[
                         ($"{consumer}.assets", "CodoMetis.TypeKit.AspNetCore", "web"),
                         ($"{consumer}.data.assets", "CodoMetis.TypeKit.EntityFrameworkCore", "data")])
            {
                AssertContains($"\"lib/{framework}/{satellite}.dll\": {{", assets, $"the restore chose the {framework} asset of {satellite}");
                AssertNotContains($"\"lib/{other}/{satellite}.dll\": {{", assets, $"and not the {other} one");
                AssertContains($"runtime-{binary}={runtime}\n", $"{consumer}.out", $"and the native binary is .NET {runtime}");
            }
            var warnings = Read($"{consumer}.warnings");
            if (warnings.Length > 0)
            {
                Console.WriteLine("  FAIL: trim or AOT warnings from the packages or the woven code");
                foreach (var line in SplitLines(warnings).Take(20)) Console.WriteLine("      " + line);
                _failed = true;
            }
            else
            {
                Console.WriteLine("  ok: no trim or AOT warning names a package or a woven value object");
            }
            AssertContains("""json={"Id":"0199aaaa-bbbb-7ccc-8ddd-eeeeeeeeeeee","Code":"ABC","Name":"n","Quantity":3,"Amount":1.5,"Link":"https://x.test/a","Weekday":5,"ByQuantity":{"7":1},"ByDay":{"Monday":2}}""",
                           $"{consumer}.out", "every JSON strategy writes through a context that lists no wrapped type");
            AssertContains("json-roundtrip=True", $"{consumer}.out", "and reads back what it wrote");
            AssertContains("json-refused=THREW JsonException: Code refused the JSON value (NotUpperCase)", $"{consumer}.out", "the generated JSON converter applies Create");
            AssertContains("json-number-handling=\"2.5\"", $"{consumer}.out", "the options' number handling applies to a wrapped number");
            AssertContains("stored=abc", $"{consumer}.out", "StoredJsonConverterFactory reads without the rules");
            AssertContains("""decimal-string="7.8" True string""", $"{consumer}.out", "a decimal converter reaches a value object through a context that lists no decimal, and describes it");
            AssertContains("""decimal-factory="7.8" string {"Price":"7.8"} string string""", $"{consumer}.out", "a factory in the options and one a property names are asked for the converter they make, and the stored-JSON factory keeps the generated description");
            AssertContains("openapi-decimal=\"string\" \"decimal\"", $"{consumer}.out", "the document describes a value object over a decimal as the described converter writes it");
            AssertContains("option-refused=THREW NotSupportedException: Option<Int32> is not a wire type", $"{consumer}.out", "Option refuses JSON with its own message");
            AssertContains("arithmetic=7.0 42 OverflowException", $"{consumer}.out", "the operators a value object declares are the wrapped type's, through generic code and in a checked context");
            AssertContains("parse=42 Monday https://p.test/ 2026-09-27", $"{consumer}.out", "the generated Parse, including through a TypeConverter");
            AssertContains("parse-after-lookup=True 2026-09-27T12:00:00Z", $"{consumer}.out", "and after TypeDescriptor described the wrapped type unregistered");
            AssertContains("tryparse-refused=False", $"{consumer}.out", "the generated TryParse applies Create");
            AssertContains("openapi=200", $"{consumer}.out", "the OpenAPI document is generated");
            AssertContains("""openapi-component={"type":"string","format":"uuid"}""", $"{consumer}.out", "OrderId is a uuid component");
            AssertContains("""openapi-parameter={"type":"string","format":"uuid"}""", $"{consumer}.out", "the route parameter is a uuid");
            AssertContains("""openapi-items={"$ref":"#/components/schemas/Quantity"}""", $"{consumer}.out", "a list of value objects keeps its items");
            AssertContains("""openapi-set={"enum":["Open","Shipped","sent-back"],"type":"string"}""", $"{consumer}.out", "a closed set is a string enum of its members' names, the declared one of a member that has one");
            AssertContains("bound=200", $"{consumer}.out", "a route parameter binds through the generated TryParse");
            AssertContains("result-success=\"ABC\"", $"{consumer}.out", "ToHttpResult answers a success with its value");
            AssertContains("""refused-value=400 {"code":["NotUpperCase"],"limit":["Unreadable"]}""", $"{consumer}.out", "WithValueObjectFaults() names the refused route value's fault and the unreadable query value, from the handler's parameters and the generated attribute, under the Request Delegate Generator");
            AssertContains("refused-value-bound=ABC", $"{consumer}.out", "and a request that binds reaches its handler");
            AssertContains("result-fault=422 application/problem+json NotUpperCase", $"{consumer}.out", "and a fault as problem details with its mapped status");
            AssertContains("result-responses=200,400,422", $"{consumer}.out", "the document lists the value and each mapped status");
            AssertContains("fault-kind=404 NotFound The account does not exist. ACC-NotFound", $"{consumer}.out", "a fault set is answered by its kind, its description the detail, the host's extension from the fault feature");
            AssertContains("fault-strict=422 EmailTaken - ACC-EmailTaken", $"{consumer}.out", "an endpoint's status replaces the kind's");
            AssertContains("fault-detail=409 EmailTaken In use since 3 May. ACC-EmailTaken", $"{consumer}.out", "a Fault's detail reaches the problem");
            AssertContains("fault-rule=409 Billing.Rule.Reserved", $"{consumer}.out", "a nested enum's rule is named after its nesting chain under Native AOT");
            AssertContains("fault-rule-set=409 OrderStatus.Shipped", $"{consumer}.out", "a closed set's rule is its qualified name");
            AssertContains("fault-created=201 /accounts/a1", $"{consumer}.out", "the endpoint's own success, with its Location");
            AssertContains("fault-responses=200,404,422", $"{consumer}.out", "the document lists the endpoint's status in place of the kind's");
            AssertContains("composed-shared=422 NotUpperCase - ACC-NotUpperCase", $"{consumer}.out", "a fault of the second type is answered as its type is mapped");
            AssertContains("composed-own=409 EmailTaken In use since 3 May. ACC-EmailTaken", $"{consumer}.out", "and one of the first, with its detail");
            AssertContains("composed-responses=204,400,409,422", $"{consumer}.out", "the document lists both types' statuses, ascending, without the member the route leaves out");
            AssertContains("malformed=400", $"{consumer}.out", "a malformed route parameter is a 400");
            AssertContains("patch=Value(ABC) Null", $"{consumer}.out", "a Patch<T> reads a value object and a null through the context under Native AOT");
            AssertContains("""ignore-default={} {"Points":7,"Raw":7} {"Points":0}""", $"{consumer}.out", "under WhenWritingDefault the modifier leaves a class value object over 0 out as the int is, and without it the serializer writes it");
            AssertContains("""set-json={"Status":"Shipped","Counts":{"Open":1}}""", $"{consumer}.out", "a closed set writes its name through the context, as a value and as a dictionary key");
            AssertContains("set-json-read=True 2", $"{consumer}.out", "and reads the members themselves back");
            AssertContains("""set-named={"Status":"sent-back","Counts":{"sent-back":1}} True True False sent-back""", $"{consumer}.out", "a member that declares its name with [MemberName] is written, read and parsed by it, and its field's name is no name");
            if (framework == HighFramework)
            {
                AssertContains("union-json=5 \"a\" a 5", $"{consumer}.out", "a value object over a C# 15 union writes and reads each case as the union does, through a context that lists the union");
                AssertContains("union-no-case=THREW ArgumentNullException: Ref wraps no null.", $"{consumer}.out", "From rejects a union that holds no case");
                AssertContains("union-classified=5 ABC 5 Open", $"{consumer}.out", "ValueObjectUnionClassifier reads a union over a value object and one over a closed set by token under Native AOT, named on the union and from the options");
                AssertContains("""closed-json={"$type":"Disc","Radius":2} Disc { Radius = 2 }""", $"{consumer}.out", "a value object over a closed hierarchy writes and reads its discriminator");
                AssertContains("""net11-numbers={"Price":3.75,"Signal":0.5,"Counts":{"3.75":1}} "3.75" 3.750 3.750 -2""", $"{consumer}.out", "a value object over Decimal128 or BFloat16 writes, reads, parses, formats and adds as the wrapped type, through a context that lists neither");
            }
            AssertContains("patch-refused=400", $"{consumer}.out", "a value object a patch wraps still refuses");
            AssertContains("""openapi-patch={"type":["null","string"],"description":"A JSON Merge Patch field: absent leaves the value as it is, null clears it, a value sets it."} required=none""", $"{consumer}.out", "a patch property is its wrapped type's schema, inlined and nullable, and not required");
            AssertContains("ef-insert=1", $"{consumer}.out", "EF Core writes value objects through the compiled model");
            AssertContains("ef-value=2", $"{consumer}.out", ".Value translates in a precompiled query");
            AssertContains("ef-arithmetic=6 4", $"{consumer}.out", "a generated operator translates in a precompiled query, with another operand and between two value objects");
            AssertContains("ef-parameter=ABC", $"{consumer}.out", "a value-object parameter is mapped at run time");
            AssertContains("ef-stored=lower", $"{consumer}.out", "a stored value the rules refuse is read without them");
            AssertContains("ef-identity=1,2", $"{consumer}.out", "a key over an integer is generated by the database");
            AssertContains("""ef-set-stored=Shipped {"Quantity":3,"Status":"Open"}""", $"{consumer}.out", "a closed set is its name in a column and in a JSON column, through the compiled model");
            AssertContains("ef-set-parameter=Shipped", $"{consumer}.out", "a closed-set parameter is mapped at run time");
            AssertContains("ef-json-column=Open 3", $"{consumer}.out", "a JSON column reads a closed set and a value object back in a precompiled query");
            AssertContains("ef-first-or-none=THREW InvalidOperationException: Query wasn't precompiled", $"{consumer}.out", "a query helper is not precompiled, as the docs say: the base package's FirstOrNone on a query");
            AssertContains("ef-first-or-none-async=THREW InvalidOperationException: Query wasn't precompiled", $"{consumer}.out", "and the EF satellite's FirstOrNoneAsync");
            AssertContains("ef-first-or-none-written=True", $"{consumer}.out", "the docs' workaround, the operators written at the call site, runs");
        }

        private void AotProject(string framework, string template, string path, params string[] packages)
        {
            NewProject(framework, template, path, packages);
            Run("dotnet", "add", "reference", "../Domain/Domain.csproj");
            // PublishAot, the interceptors EF's precompiled queries are, and itemised package warnings.
            var project = Path.Combine(_cwd, $"{Path.GetFileName(path)}.csproj");
            File.WriteAllText(project, File.ReadAllText(project).Replace("</PropertyGroup>",
                "  <PublishAot>true</PublishAot>\n    <TrimmerSingleWarn>false</TrimmerSingleWarn>\n" +
                "    <InterceptorsNamespaces>$(InterceptorsNamespaces);Microsoft.EntityFrameworkCore.GeneratedInterceptors</InterceptorsNamespaces>\n  </PropertyGroup>",
                StringComparison.Ordinal));
        }

        // Publishes, keeps the warnings that name a package or a woven value object, runs the native binary.
        private void AotPublishAndRun(string consumer, string name)
        {
            var output = Path.Combine(Work, consumer, $"{name}.out");
            var publish = Run("dotnet", "publish", "-c", "Release", "-o", output);
            Save($"{consumer}.{name}.publish", publish);
            var warnings = SplitLines(publish).Where(line => IlWarning().IsMatch(line) && PackageOrWoven().IsMatch(line))
                                             .Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal);
            File.AppendAllLines(Path.Combine(Work, $"{consumer}.warnings"), warnings);

            var native = Path.Combine(output, OperatingSystem.IsWindows() ? $"{name}.exe" : name);
            var executable = File.Exists(native) && (OperatingSystem.IsWindows() || File.GetUnixFileMode(native).HasFlag(UnixFileMode.UserExecute));
            if (executable && !File.Exists(Path.Combine(output, $"{name}.dll")))
            {
                Console.WriteLine($"  ok: {name} is published as native code");
            }
            else
            {
                Console.WriteLine($"  FAIL: {name} was not published as a native executable");
                _failed = true;
            }
            File.AppendAllText(Path.Combine(Work, $"{consumer}.out"), Run(native) + "\n");
        }

        // ── walkthrough: the orders service of docs/walkthrough.md ─────────────────────────────────────
        //
        // One web project on the four packages a service uses, as a reader would set it up: what the page shows is
        // what it compiles. It prints each answer as name=value, the SQL EF Core runs and its log lines, and every
        // expectation is read from the page's comments (WalkthroughPage), never written here: a changed answer fails
        // until the page says it. ReadmeSampleTests holds the page's blocks to these sources, so an edit to a stated
        // answer is an edit here too, which selects the pack lane; WalkthroughTests runs the same service in memory
        // on every test leg.

        private void Walkthrough()
        {
            Console.WriteLine("==> walkthrough: the orders service docs/walkthrough.md follows");
            NewProject("web", "walkthrough", "CodoMetis.TypeKit.Generators", "CodoMetis.TypeKit.EntityFrameworkCore", "CodoMetis.TypeKit.AspNetCore", "CodoMetis.TypeKit.Serilog");
            Run("dotnet", "add", "package", "Microsoft.EntityFrameworkCore.Sqlite", "--version", CentralVersion("Microsoft.EntityFrameworkCore.Relational"));
            Run("dotnet", "add", "package", "Microsoft.AspNetCore.OpenApi", "--version", CentralVersion("Microsoft.AspNetCore.OpenApi"));
            Run("dotnet", "add", "package", "Serilog.Sinks.Console", "--version", CentralVersion("Serilog.Sinks.Console"));
            foreach (var source in (string[])["Orders.cs", "OrderEndpoints.cs", "Tour.cs", "Program.cs"]) Write(source, $"walkthrough/{source}");

            Save("walkthrough.build", Run("dotnet", "build"));
            ListPackages("walkthrough.packages");
            var ran = RunBuilt("walkthrough", WebRuntime);

            Console.WriteLine("==> walkthrough: asserting against docs/walkthrough.md");
            AssertNoBorrowedAnalyzer("walkthrough.build");
            AssertContains("> CodoMetis.TypeKit.Generators ", "walkthrough.packages", "the generators resolved from the feed");
            AssertContains("> CodoMetis.TypeKit.Serilog ", "walkthrough.packages", "the Serilog package resolved from the feed");
            AssertVersions("walkthrough.packages");
            if (!ran) return;

            var page = File.ReadAllText(Path.Combine(repoRoot, WalkthroughPage.Path));
            var lines = SplitLines(Read("walkthrough.out")).ToList();
            var answers = lines.Select(line => AnswerLine().Match(line)).Where(match => match.Success)
                               .ToDictionary(match => match.Groups["name"].Value, match => match.Groups["value"].Value, StringComparer.Ordinal);

            foreach (var name in WalkthroughPage.Declarations(page).Union(answers.Keys, StringComparer.Ordinal))
            {
                var value = answers.GetValueOrDefault(name);
                AssertStated(page, WalkthroughPage.Answer(name), stated => value is not null && WalkthroughPage.Is(stated, value),
                             value is null ? $"{name} is stated, and the service never answered it" : $"{name} is what the page states");
            }
            var logged = lines.Where(line => line.StartsWith("[INF] ", StringComparison.Ordinal)).ToList();
            AssertStated(page, "log.Information(\"Placed", stated => WalkthroughPage.Within(stated, logged), "the log line is what the page states: the address masked");
            AssertStated(page, "order.Quantity.Value >= minimum.Value", stated => WalkthroughPage.Within(stated, lines), ".Value in the query is the column in the SQL EF Core logs");
            AssertStated(page, "Database.EnsureCreated()", stated => WalkthroughPage.Within(stated, lines), "each value object is a column of its underlying type");
            if (logged.Count == 0 || logged.Any(line => line.Contains("ann@example.com", StringComparison.Ordinal)))
            {
                Console.WriteLine("  FAIL: the e-mail address is masked in every log line, and there is one");
                foreach (var line in logged) Console.WriteLine("      " + line);
                _failed = true;
            }
            else
            {
                Console.WriteLine("  ok: the e-mail address is masked in every log line");
            }
        }

        // ── net11: a web application on net11.0, with OpenAPI 11 and EF Core 11 ────────────────────────
        //
        // The two layouts issue 275 measured. Host is the one the ASP.NET Core package's README recommends: OpenAPI
        // and the satellites in the web project, the generators in the domain project, which hands them on through
        // the project reference, so Metalama compiles the host too. Web is everything in one project. Both compile
        // the sources of `host` and `layered`, and are held to what `host` prints on net10.0.
        //
        // Each is also a consumer that installs the satellites' net11.0 assets, which are built against other
        // versions of EF Core and Microsoft.OpenApi than the net10.0 ones (issues 285 and 286): the assets file
        // says which asset the restore chose, and the run says that it works.

        private void Net11()
        {
            const string framework = "net11.0";
            var ef = CentralVersion("Microsoft.EntityFrameworkCore.Relational", framework);
            var openApi = CentralVersion("Microsoft.AspNetCore.OpenApi", framework);

            Console.WriteLine($"==> net11: Domain references CodoMetis.TypeKit.Generators, on {framework}");
            NewProject(framework, "classlib", "net11/Domain", ["CodoMetis.TypeKit.Generators"]);
            Write("Shop.cs", "layered/Domain/Shop.cs");

            Console.WriteLine($"==> net11: Host has OpenAPI {openApi} and EF Core {ef}, and reaches the generators through Domain");
            NewProject(framework, "web", "net11/Host", ["CodoMetis.TypeKit.EntityFrameworkCore", "CodoMetis.TypeKit.AspNetCore"]);
            Run("dotnet", "add", "package", "Microsoft.EntityFrameworkCore.Sqlite", "--version", ef);
            Run("dotnet", "add", "package", "Microsoft.AspNetCore.OpenApi", "--version", openApi);
            Run("dotnet", "add", "reference", "../Domain/Domain.csproj");
            Write("Program.cs", "host/Program.cs");
            BuildAndRun("net11.host");

            Console.WriteLine($"==> net11: Web has the generators, OpenAPI {openApi} and EF Core {ef} in one project");
            NewProject(framework, "web", "net11/Web", ["CodoMetis.TypeKit.Generators", "CodoMetis.TypeKit.EntityFrameworkCore", "CodoMetis.TypeKit.AspNetCore"]);
            Run("dotnet", "add", "package", "Microsoft.EntityFrameworkCore.Sqlite", "--version", ef);
            Run("dotnet", "add", "package", "Microsoft.AspNetCore.OpenApi", "--version", openApi);
            Write("Shop.cs", "layered/Domain/Shop.cs");
            Write("Program.cs", "host/Program.cs");
            // The route parameter's value object is declared in this project, so ASP.NET's analyzer reads it before
            // it is generated: ASP0020, an error and a false alarm the docs tell a reader to suppress (decision 12).
            var web = Path.Combine(_cwd, "Web.csproj");
            File.WriteAllText(web, File.ReadAllText(web).Replace("</PropertyGroup>", "  <NoWarn>$(NoWarn);ASP0020</NoWarn>\n  </PropertyGroup>", StringComparison.Ordinal));
            BuildAndRun("net11.web");

            Console.WriteLine("==> net11: Checks has the generators and the test assertions, and asserts on a union error's case");
            NewProject(framework, "console", "net11/Checks", ["CodoMetis.TypeKit.Generators", "CodoMetis.TypeKit.Testing"]);
            Write("Program.cs", "net11/Program.cs");
            BuildAndRun("net11.checks");

            Console.WriteLine("==> net11: asserting");
            foreach (var consumer in (string[])["net11.host", "net11.web"])
            {
                Console.WriteLine($"  {consumer}:");
                AssertNoBorrowedAnalyzer($"{consumer}.build");
                AssertContains("> CodoMetis.TypeKit.Generators ", $"{consumer}.packages", "the generators are in the web project's graph, so Metalama compiles it");
                AssertContains("> Metalama.Framework ", $"{consumer}.packages", "and Metalama with them");
                AssertVersions($"{consumer}.packages");
                AssertMatches($@"> Microsoft\.AspNetCore\.OpenApi +{Regex.Escape(openApi)} ", $"{consumer}.packages", $"Microsoft.AspNetCore.OpenApi is referenced at {openApi}, whose source generator the build loaded");
                // In the assets file a chosen asset is a key ("...dll": {), a file the package merely holds is a string.
                foreach (var satellite in (string[])["CodoMetis.TypeKit.AspNetCore", "CodoMetis.TypeKit.EntityFrameworkCore"])
                {
                    AssertContains($"\"lib/{framework}/{satellite}.dll\": {{", $"{consumer}.assets", $"the restore chose the {framework} asset of {satellite}");
                    AssertNotContains($"\"lib/net10.0/{satellite}.dll\": {{", $"{consumer}.assets", "and not the net10.0 one");
                }
                AssertContains("""openapi-component={"type":"string","format":"uuid"}""", $"{consumer}.out", "OrderId is a uuid component in the document OpenAPI 11 writes");
                AssertContains("""openapi-parameter={"type":"string","format":"uuid"}""", $"{consumer}.out", "the route parameter is a uuid");
                AssertContains("""openapi-items={"$ref":"#/components/schemas/Quantity"}""", $"{consumer}.out", "a list of value objects keeps its items");
                AssertContains("bound=200", $"{consumer}.out", "a route parameter binds through the generated TryParse");
                AssertContains("malformed=400", $"{consumer}.out", "a malformed route parameter is a 400");
                AssertContains("\"o\".\"Code\" LIKE", $"{consumer}.out", ".Value in a query translates to the bare column on EF Core 11");
                AssertContains("found=ABC:2", $"{consumer}.out", "value objects round-trip through the database");
            }

            Console.WriteLine("  net11.checks:");
            AssertVersions("net11.checks.packages");
            AssertContains($"\"lib/{framework}/CodoMetis.TypeKit.Testing.dll\": {{", "net11.checks.assets", $"the restore chose the {framework} asset of CodoMetis.TypeKit.Testing");
            AssertNotContains("\"lib/net10.0/CodoMetis.TypeKit.Testing.dll\": {", "net11.checks.assets", "and not the net10.0 one");
            AssertContains("case=SlugTooLong:13", "net11.checks.out", "ShouldBeCase hands back the case of a union error, in a woven net11.0 project");
            AssertContains("case-failed=Expected the case SlugTooLong, but the SlugFault is the case SlugBlank (its content is not printed).", "net11.checks.out", "a failed ShouldBeCase names both cases");
            // The base package's net11.0 asset is the one that reads a union's case (issue 331); the net10.0 one prints the union's type.
            AssertContains($"\"lib/{framework}/CodoMetis.TypeKit.dll\": {{", "net11.checks.assets", $"the restore chose the {framework} asset of CodoMetis.TypeKit");
            AssertNotContains("\"lib/net10.0/CodoMetis.TypeKit.dll\": {", "net11.checks.assets", "and not the net10.0 one");
            AssertContains("refused=Slug refused \"much-too-long\", which the call site declared known-good (SlugTooLong { Length = 13 }).", "net11.checks.out", "FromKnownGood's refusal names the case of the union error, not the union");
            AssertContains("success-failed=Expected a success, but the Result<Slug, SlugFault> is the error SlugBlank { }.", "net11.checks.out", "and so does a failed ShouldBeSuccess");

            Net11Guard();
        }

        // net11's guard: CMTK0010 over C# 15's unions and closed classes, in a woven project. The analyzer asks the compiler whether a type is a union or a closed class (decision 142), and where Metalama
        // compiles a project, the compiler is Metalama's: a union declared with `union` shows no [Union] in source, so a
        // compiler without the answer would refuse it. The verifier tests run Microsoft.CodeAnalysis 5.0.0 and the
        // Unions tests 5.9.0; this is the build a consumer runs.
        private void Net11Guard()
        {
            Console.WriteLine("==> net11: Guard is woven, and constrains type parameters to unions and closed classes");
            NewProject(HighFramework, "classlib", "net11/Guard", ["CodoMetis.TypeKit.Generators"]);
            Write("Guard.cs", "net11/Guard.cs");
            Save("net11.guard", RunFailing("dotnet", "build", "--no-incremental"));

            Console.WriteLine("==> net11: asserting the guard");
            AssertContains("error CMTK0010: 'Boxed', the type argument for 'TUnion' of 'Cases<TUnion>', is not a union", "net11.guard", "CMTK0010 fires for [UnionType] given an IUnion that is no union");
            AssertContains("error CMTK0010: 'Circle', the type argument for 'TRoot' of 'Variants<TRoot>', is not a closed class or record", "net11.guard", "CMTK0010 fires for [ClosedHierarchy] given a closed class's subtype");
            AssertNotContains("'Pet', the type argument", "net11.guard", "a union declared with `union` meets [UnionType] under Metalama's compiler");
            AssertNotContains("'Shape', the type argument", "net11.guard", "a closed class meets [ClosedHierarchy] under Metalama's compiler");
        }

        // ── floors: a net11.0 application that holds the 10 line of EF Core and OpenAPI ────────────────
        //
        // On net11.0 the satellites require the 11 line of what they integrate with (decision 120, its first rule),
        // and the changelog's "Changed" says who that reaches and both ways out. This is the application it reaches:
        // the host of `net11`, with the references it had on 2.3.x. Each step is one sentence of the changelog, so a
        // step that stops holding means the sentence is wrong, and the sentence is what gets corrected.
        //
        // What it found when it was written (2026-11-29, NuGet of SDK 11.0.100): NU1605 is the answer for a package
        // the project references itself, Microsoft.AspNetCore.OpenApi, Microsoft.EntityFrameworkCore or its
        // Relational package. A project that references only Microsoft's provider for EF Core 10 gets no error at
        // all: the provider's own dependency is a floor with no ceiling, so EF Core 11 is restored under it, the
        // build passes, and the first use of the provider throws MissingMethodException. That is the step between.
        //
        // The paths of NU1605 are read, not its sentence: NuGet translates the sentence.

        private void Floors()
        {
            const string framework = HighFramework;
            const string efCore = "Microsoft.EntityFrameworkCore", relational = "Microsoft.EntityFrameworkCore.Relational";
            const string provider = "Microsoft.EntityFrameworkCore.Sqlite", openApi = "Microsoft.AspNetCore.OpenApi";
            var lowEf = CentralVersion(relational);
            var lowOpenApi = CentralVersion(openApi);
            var highEf = CentralVersion(relational, framework);
            var highOpenApi = CentralVersion(openApi, framework);

            Console.WriteLine($"==> floors: Domain references CodoMetis.TypeKit.Generators, on {framework}");
            NewProject(framework, "classlib", "floors/Domain", ["CodoMetis.TypeKit.Generators"]);
            Write("Shop.cs", "layered/Domain/Shop.cs");

            Console.WriteLine($"==> floors: Host has the satellites, and holds EF Core {lowEf} and OpenAPI {lowOpenApi} as it did on {PublishedVersion}");
            NewProject(framework, "web", "floors/Host", ["CodoMetis.TypeKit.EntityFrameworkCore", "CodoMetis.TypeKit.AspNetCore"]);
            Run("dotnet", "add", "reference", "../Domain/Domain.csproj");
            Write("Program.cs", "host/Program.cs");

            Reference((provider, lowEf), (openApi, lowOpenApi));
            Save("floors.held.restore", Lines(RunFailing("dotnet", "restore"), "NU1"));
            Console.WriteLine("  the provider and OpenAPI held:");
            AssertDowngrade("floors.held.restore", openApi, $"Host -> CodoMetis.TypeKit.AspNetCore {_version} -> {openApi} (>= {highOpenApi})", lowOpenApi);
            AssertNotContains(efCore, "floors.held.restore", "and the restore says nothing of EF Core, which the project references through its provider only");

            // One at a time: with both, NuGet reports the nearer one and never walks to the other.
            Reference((openApi, highOpenApi));
            foreach (var (id, requiring) in ((string Id, string Requiring)[])[
                         (relational, $"Host -> CodoMetis.TypeKit.EntityFrameworkCore {_version} -> {relational} (>= {highEf})"),
                         (efCore, $"Host -> CodoMetis.TypeKit.EntityFrameworkCore {_version} -> {relational} {highEf} -> {efCore} (>= {highEf}")])
            {
                Reference((efCore, null), (relational, null), (id, lowEf));
                Save("floors.direct.restore", Lines(RunFailing("dotnet", "restore"), "NU1"));
                Console.WriteLine($"  {id} referenced by the project itself:");
                AssertDowngrade("floors.direct.restore", id, requiring, lowEf);
            }

            // The step between: nothing fails until the application runs.
            Reference((efCore, null), (relational, null));
            Run("dotnet", "build");
            ListPackages("floors.mixed.packages");
            var (code, crashed) = Exec("dotnet", ["run", "--no-build", "--no-launch-profile"]);
            Save("floors.mixed.out", crashed);
            Console.WriteLine($"  the provider alone on {lowEf}:");
            AssertMatches($@"> {Regex.Escape(provider)} +{Regex.Escape(lowEf)} ", "floors.mixed.packages", $"the project restores and builds with its provider on {lowEf}");
            AssertMatches($@"> {Regex.Escape(relational)} +{Regex.Escape(highEf)} ", "floors.mixed.packages", $"over EF Core {highEf}, which the satellite brought");
            AssertContains("malformed=400", "floors.mixed.out", "the application starts, and answers until it reaches EF Core");
            AssertContains("System.MissingMethodException: Method not found: 'Void Microsoft.EntityFrameworkCore.", "floors.mixed.out", $"where the {lowEf} provider calls a member EF Core {highEf} no longer has");
            AssertNotContains("found=", "floors.mixed.out", "and no query ran");
            if (code == 0)
            {
                Console.WriteLine("  FAIL: the application exited with 0");
                _failed = true;
            }

            Console.WriteLine($"==> floors: the first way out, the references raised to EF Core {highEf} and OpenAPI {highOpenApi}");
            Reference((provider, highEf), (openApi, highOpenApi));
            BuildAndRun("floors.raised");
            AssertRanAsHost("floors.raised");
            foreach (var satellite in (string[])["CodoMetis.TypeKit.AspNetCore", "CodoMetis.TypeKit.EntityFrameworkCore"])
                AssertContains($"\"lib/{framework}/{satellite}.dll\": {{", "floors.raised.assets", $"on the {framework} asset of {satellite}");

            // The second way out, on the packages nuget.org has. The generators stay in the domain project
            // (PrivateAssets), as the changelog's "Fixed" tells a 2.3.x web project on SDK 11: Metalama 2026.1 does
            // not compile the host, so this builds whatever SDKs are installed beside SDK 11.
            Console.WriteLine($"==> floors: the second way out, the published {PublishedVersion} packages with EF Core {lowEf} and OpenAPI {lowOpenApi}, on {framework}");
            NewProjectIn(Path.Combine(Published(), "floors", "Domain"), framework, "classlib");
            Write("Shop.cs", "layered/Domain/Shop.cs");
            Reference(("CodoMetis.TypeKit.Generators", PublishedVersion));
            var domain = Path.Combine(_cwd, "Domain.csproj");
            File.WriteAllText(domain, File.ReadAllText(domain).Replace($"Version=\"{PublishedVersion}\" />", $"Version=\"{PublishedVersion}\" PrivateAssets=\"all\" />", StringComparison.Ordinal));
            NewProjectIn(Path.Combine(Published(), "floors", "Host"), framework, "web");
            Reference(("CodoMetis.TypeKit.EntityFrameworkCore", PublishedVersion), ("CodoMetis.TypeKit.AspNetCore", PublishedVersion), (provider, lowEf), (openApi, lowOpenApi));
            Run("dotnet", "add", "reference", "../Domain/Domain.csproj");
            Write("Program.cs", "host/Program.cs");
            BuildAndRun("floors.stayed");
            AssertRanAsHost("floors.stayed");
            foreach (var satellite in (string[])["CodoMetis.TypeKit.AspNetCore", "CodoMetis.TypeKit.EntityFrameworkCore"])
                AssertMatches($@"> {Regex.Escape(satellite)} +{Regex.Escape(PublishedVersion)} ", "floors.stayed.packages", $"on {satellite} {PublishedVersion}");
            AssertMatches($@"> {Regex.Escape(relational)} +{Regex.Escape(lowEf)} ", "floors.stayed.packages", $"over EF Core {lowEf}");
            AssertMatches($@"> {Regex.Escape(openApi)} +{Regex.Escape(lowOpenApi)} ", "floors.stayed.packages", $"and OpenAPI {lowOpenApi}");
        }

        // NU1605 for one package: the path that requires the higher version, and the project's own lower reference.
        private void AssertDowngrade(string file, string id, string requiring, string held)
        {
            AssertContains("error NU1605", file, "the restore fails with NU1605");
            AssertContains(requiring, file, $"for {id}, which the satellite requires at the higher version");
            AssertContains($"Host -> {id} (>= {held})", file, $"and the project references at {held}");
        }

        // What `host` prints, on whatever versions the project has.
        private void AssertRanAsHost(string consumer)
        {
            AssertContains("""openapi-component={"type":"string","format":"uuid"}""", $"{consumer}.out", "OrderId is a uuid component in the document");
            AssertContains("bound=200", $"{consumer}.out", "a route parameter binds through the generated TryParse");
            AssertContains("\"o\".\"Code\" LIKE", $"{consumer}.out", ".Value in a query translates to the bare column");
            AssertContains("found=ABC:2", $"{consumer}.out", "value objects round-trip through the database");
        }

        // Builds and runs the project in the current directory, and keeps the build's output, the package graph,
        // the assets file and what the run printed, each under the consumer's name.
        private void BuildAndRun(string consumer)
        {
            Save($"{consumer}.build", Run("dotnet", "build"));
            ListPackages($"{consumer}.packages");
            Save($"{consumer}.assets", File.ReadAllText(Path.Combine(_cwd, "obj", "project.assets.json")));
            Save($"{consumer}.out", Run("dotnet", "run", "--no-build", "--no-launch-profile"));
            Print($"{consumer}.out");
            _ran.Add(consumer);
        }

        // What the page states for the fragment holds; a page that no longer states it fails too.
        private void AssertStated(string page, string fragment, Func<IReadOnlyList<string>, bool> holds, string message)
        {
            IReadOnlyList<string> stated;
            try
            {
                stated = WalkthroughPage.Stated(page, fragment);
            }
            catch (InvalidOperationException e)
            {
                Console.WriteLine($"  FAIL: {message} ({e.Message})");
                _failed = true;
                return;
            }
            if (holds(stated))
            {
                Console.WriteLine($"  ok: {message}");
                return;
            }
            Console.WriteLine($"  FAIL: {message} (the page states '{string.Join(" / ", stated)}' for '{fragment.Trim()}')");
            _failed = true;
        }

        [GeneratedRegex(@"^(?<name>[a-z]\w*)=(?<value>.*)$")]
        private static partial Regex AnswerLine();

        // ── the steps ──────────────────────────────────────────────────────────────────────────────────

        // Creates a project from a template under the work directory and installs packages into it. No
        // --source flag on `dotnet add package`: it would override the mapping in nuget.config and restrict
        // the whole restore, transitive dependencies included, to the local feed.
        private void NewProject(string template, string path, params string[] packages) => NewProject(LowFramework, template, path, packages);

        // The template as the SDK has it, then the consumer's target written into the project file. `--framework`
        // offers the targets of the SDKs in the installation, so where SDK 11 is alone `--framework net10.0` is
        // refused (KB-066), and one consumer would be created two ways, by what else the machine has. Writing the
        // target is what a consumer there does. The first restore is `dotnet add package`'s, on that target.
        private void NewProject(string framework, string template, string path, string[] packages)
        {
            NewProjectIn(Path.Combine(Work, path.Replace('/', Path.DirectorySeparatorChar)), framework, template);
            foreach (var package in packages) Run("dotnet", "add", "package", package, "--version", _version);
        }

        // The same in any directory, with no package: what `floors` writes its references into by hand.
        private void NewProjectIn(string directory, string framework, string template)
        {
            _cwd = directory;
            Directory.CreateDirectory(_cwd);
            Run("dotnet", "new", template, "--no-restore", "--output", ".");
            Delete("Class1.cs");

            var project = Path.Combine(_cwd, $"{Path.GetFileName(_cwd)}.csproj");
            var created = File.Exists(project) ? File.ReadAllText(project) : "";
            if (TargetFrameworkElement().Count(created) != 1)
            {
                Console.WriteLine($"FAILED: `dotnet new {template}` did not write {project} with one <TargetFramework>, so the consumer's target cannot be set to {framework}");
                foreach (var line in SplitLines(created)) Console.WriteLine("    " + line);
                throw new Stop();
            }
            File.WriteAllText(project, TargetFrameworkElement().Replace(created, $"<TargetFramework>{framework}</TargetFramework>"));
        }

        // Writes the project's package references into its file: each id once, at this version, or gone for a null
        // one. `dotnet add package` restores first and writes nothing when the restore fails, so it cannot make the
        // project whose restore is the subject.
        private void Reference(params (string Id, string? Version)[] packages)
        {
            var project = Path.Combine(_cwd, $"{Path.GetFileName(_cwd)}.csproj");
            var text = File.ReadAllText(project);
            foreach (var (id, version) in packages)
            {
                text = Regex.Replace(text, $@"[ \t]*<PackageReference Include=""{Regex.Escape(id)}""[^>]*/>\r?\n", "");
                if (version is null) continue;
                var closing = text.LastIndexOf("</Project>", StringComparison.Ordinal);
                text = text.Insert(closing, $"  <ItemGroup>\n    <PackageReference Include=\"{id}\" Version=\"{version}\" />\n  </ItemGroup>\n");
            }
            File.WriteAllText(project, text);
        }

        private void ListPackages(string file) => Save(file, Run("dotnet", "list", "package", "--include-transitive"));

        // Third-party packages at the versions the satellites are built against, from central management: the
        // version every target gets, or the one a target's own group raises it to.
        private string CentralVersion(string id, string? framework = null)
        {
            var props = File.ReadAllText(Path.Combine(repoRoot, "Directory.Packages.props"));
            var match = framework is null
                ? Regex.Match(props, $@"Include=""{Regex.Escape(id)}"" Version=""(?<version>[^""]*)""")
                : Regex.Match(Regex.Match(props, $@"<ItemGroup Condition=""'\$\(TargetFramework\)' == '{Regex.Escape(framework)}'"">.*?</ItemGroup>", RegexOptions.Singleline).Value,
                              $@"Update=""{Regex.Escape(id)}"" Version=""(?<version>[^""]*)""");
            if (match.Success) return match.Groups["version"].Value;
            Console.WriteLine($"FAILED: no central version for {id}{(framework is null ? "" : $" on {framework}")} in Directory.Packages.props");
            throw new Stop();
        }

        // The version a consumer on that target installs: the target's own where its group raises it.
        private string VersionOn(string framework, string id) => CentralVersion(id, framework == LowFramework ? null : framework);

        // Quiet while it works, but never silent when it does not: swallowing this output once hid an
        // NU1101 behind a bare "exit code 1" in a sibling repository's CI.
        private string Run(string file, params string[] arguments)
        {
            var (code, output) = Exec(file, arguments);
            if (code == 0) return output;
            Console.WriteLine($"FAILED: {string.Join(' ', [file, .. arguments])}");
            foreach (var line in SplitLines(output)) Console.WriteLine("    " + line);
            throw new Stop();
        }

        // For the builds that must fail: the output is kept for the assertions, and a build that succeeds
        // is itself the failure being tested for.
        private string RunFailing(string file, params string[] arguments)
        {
            var (code, output) = Exec(file, arguments);
            if (code != 0) return output;
            Console.WriteLine($"FAILED: expected this to fail, and it succeeded: {string.Join(' ', [file, .. arguments])}");
            foreach (var line in SplitLines(output)) Console.WriteLine("    " + line);
            throw new Stop();
        }

        // stdout and stderr together, in order of arrival, trailing newlines trimmed.
        private (int Code, string Output) Exec(string file, string[] arguments)
        {
            var psi = new ProcessStartInfo(file == "dotnet" ? _dotnet : file) { RedirectStandardOutput = true, RedirectStandardError = true, WorkingDirectory = _cwd };
            foreach (var a in arguments) psi.ArgumentList.Add(a);
            var text = new StringBuilder();
            var gate = new object();
            using var p = new Process { StartInfo = psi };
            p.OutputDataReceived += (_, d) => { if (d.Data is not null) lock (gate) text.Append(d.Data).Append('\n'); };
            p.ErrorDataReceived += (_, d) => { if (d.Data is not null) lock (gate) text.Append(d.Data).Append('\n'); };
            try
            {
                p.Start();
            }
            catch (System.ComponentModel.Win32Exception e)
            {
                return (127, $"{file}: {e.Message}");
            }
            p.BeginOutputReadLine();
            p.BeginErrorReadLine();
            p.WaitForExit();
            lock (gate) return (p.ExitCode, text.ToString().TrimEnd('\n'));
        }

        // ── the assertions ─────────────────────────────────────────────────────────────────────────────

        private void AssertContains(string expected, string file, string message)
        {
            var text = Read(file);
            if (text.Contains(expected, StringComparison.Ordinal))
            {
                Console.WriteLine($"  ok: {message}");
                return;
            }
            Console.WriteLine($"  FAIL: {message} (expected '{expected}' in {file})");
            foreach (var line in SplitLines(text).Take(40)) Console.WriteLine("      " + line);
            _failed = true;
        }

        private void AssertNotContains(string unexpected, string file, string message)
        {
            var found = SplitLines(Read(file)).Where(line => line.Contains(unexpected, StringComparison.OrdinalIgnoreCase)).ToList();
            if (found.Count == 0)
            {
                Console.WriteLine($"  ok: {message}");
                return;
            }
            Console.WriteLine($"  FAIL: {message} (did not expect '{unexpected}' in {file})");
            foreach (var line in found.Take(10)) Console.WriteLine("      " + line);
            _failed = true;
        }

        private void AssertMatches([StringSyntax(StringSyntaxAttribute.Regex)] string pattern, string file, string message)
        {
            var text = Read(file);
            if (Regex.IsMatch(text, pattern))
            {
                Console.WriteLine($"  ok: {message}");
                return;
            }
            Console.WriteLine($"  FAIL: {message} (expected a match of '{pattern}' in {file})");
            foreach (var line in SplitLines(text).Take(40)) Console.WriteLine("      " + line);
            _failed = true;
        }

        // No analyzer of the SDK was replaced by an older SDK's. Metalama says LAMA0617 when its compiler's Roslyn is
        // older than an analyzer of the SDK needs and it found a compatible one in another installed SDK; with no
        // other SDK installed the same build fails with LAMA0625 (design/knowledge/KB-060). So a build without the
        // warning does not depend on what else is installed.
        private void AssertNoBorrowedAnalyzer(string build) =>
            AssertNotContains("LAMA0617", build, "Metalama's compiler loaded every analyzer of the SDK itself, none taken from another installed SDK (LAMA0617)");

        // Every CodoMetis.TypeKit package in the graph resolved at the version just packed.
        private void AssertVersions(string listing)
        {
            var ours = SplitLines(Read(listing)).Where(line => line.Contains("> CodoMetis.TypeKit", StringComparison.Ordinal)).ToList();
            if (ours.Any(line => !line.Contains($" {_version}", StringComparison.Ordinal)))
            {
                Console.WriteLine($"  FAIL: a CodoMetis.TypeKit package resolved at a version other than {_version}");
                foreach (var line in ours) Console.WriteLine("      " + line);
                _failed = true;
            }
            else
            {
                Console.WriteLine($"  ok: every CodoMetis.TypeKit package resolved at {_version}");
            }
        }

        // ── files ──────────────────────────────────────────────────────────────────────────────────────

        // A consumer's source, embedded from Consumers/, written into the current project.
        private void Write(string name, string source)
        {
            using var stream = typeof(Smoke).Assembly.GetManifestResourceNames()
                                            .Where(resource => resource.Replace('\\', '/') == source)
                                            .Select(resource => typeof(Smoke).Assembly.GetManifestResourceStream(resource)!)
                                            .Single();
            using var file = File.Create(Path.Combine(_cwd, name));
            stream.CopyTo(file);
        }

        private void Delete(string name) => File.Delete(Path.Combine(_cwd, name));

        private void Save(string file, string output) => File.WriteAllText(Path.Combine(Work, file), output + "\n");

        private string Read(string file) => File.ReadAllText(Path.Combine(Work, file));

        private void Print(string file)
        {
            foreach (var line in SplitLines(Read(file))) Console.WriteLine("      " + line);
        }

        // The lines of a build's output that name one file, as `grep -F` kept them.
        private static string Lines(string output, string fragment) =>
            string.Join('\n', SplitLines(output).Where(line => line.Contains(fragment, StringComparison.Ordinal)));

        private static IEnumerable<string> SplitLines(string text) =>
            text.Replace("\r\n", "\n").TrimEnd('\n') is { Length: > 0 } trimmed ? trimmed.Split('\n') : [];

        private static string? OnPath(string name)
        {
            foreach (var directory in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
            {
                var candidate = Path.Combine(directory, name);
                if (File.Exists(candidate)) return candidate;
            }
            return null;
        }

        [GeneratedRegex(@"<TargetFramework>[^<]*</TargetFramework>")]
        private static partial Regex TargetFrameworkElement();

        [GeneratedRegex(@"warning IL[0-9]{4}")]
        private static partial Regex IlWarning();

        [GeneratedRegex(@"CodoMetis|Shop\.")]
        private static partial Regex PackageOrWoven();
    }
}
