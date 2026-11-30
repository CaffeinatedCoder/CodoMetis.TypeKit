# 0136. A package has a `net11.0` asset when its code or its dependencies differ there, every package's tests run on both targets, and the smoke test publishes Native AOT per target and holds the application on the lower floors

Date: 2026-11-29
Status: accepted

Context: 2026-11-29, issue #208; carries out the fifth rule of
[decision 120](0120-a-net11-0-target-and-documented-floor-raises-join-a-minor.md), "each target is run, not assumed",
and the last point of its first rule, "a consumer that holds the lower version gets the NU1605 the changelog
describes". Issue #208 asks for a `net11.0` target "to every shipping package". The EF Core and ASP.NET Core packages
have one since pull request 292, and the base, Generators, Serilog and Testing packages do not. The maintainer was
asked what 2.4.0 does with those four, with the measurements below, and decided: "net10.0 only, tests on both".
[Decision 131](0131-the-sdk-pin-moves-to-11-0-1xx.md) left the `net11.0` run of the facts project to #208.

## Decision

**A package gets a `net11.0` asset with the first code or dependency that differs there, and not before.** That is
decision 120's "when a feature needs it", applied per package. The EF Core and ASP.NET Core packages have the asset:
each requires the 11 line of what it integrates with, and compiles code for it (`NET11_0_OR_GREATER`). The base,
Generators, Serilog and Testing packages keep one `net10.0` asset in `2.4.0-preview.1`. Built for `net11.0` from the
same sources, each is the assembly its `net10.0` build is (Evidence), so the second asset would be a copy, and a
`net11.0` application already restores and runs the first. Each gets the target in the pull request of the feature
that needs it: Testing with #210, the base package with #211 if its benchmark shows a gain. #212 needs none: the
generators read the wrapped type's interfaces, and the wrapped type is the application's. Issue #208's "every
shipping package" is narrowed to this.

**The tests of every package run on both targets.** A package without a `net11.0` asset is still what a `net11.0`
application runs, on the .NET 11 runtime, and the frameworks under it answer differently there. The four test
projects, `CodoMetis.TypeKit.Tests`, `.Generators.Tests`, `.Serilog.Tests` and `.Testing.Tests`, have `net11.0` beside
`net10.0`, as the two satellites' have, so every test leg runs them on both runtimes against the one asset. A test
whose answer differs says so under `NET11_0_OR_GREATER` with the fact that explains it, as the satellites' tests do.
The probes stay a `net10.0` assembly, as they are for the satellites' `net11.0` tests: a project woven on `net11.0`,
which Metalama 2027 compiles at C# 15, is the smoke test's (`net11`, `aot11`, `floors`).

**A convention test holds both, by discovery.** `PackageTargetTests` reads every project of `src/` from MSBuild's
evaluation. A target beside `net10.0` needs a reason the test can find: a source under that target's symbol, or a
package reference whose central version `Directory.Packages.props` raises for that target. A source under the symbol
in a package without the target fails too, since no asset would hold it. And the test project of every package has
every target any package has. It names no package and no target but the floor.

**The smoke test publishes with Native AOT once per target.** `aot` on `net10.0` and `aot11` on `net11.0`, the same
sources: a domain library with the generators, a web application with the OpenAPI package, and a console application
with the EF Core package, its compiled model and precompiled queries written by `dotnet ef` of that line. Each run
is held to the same answers, and to its target: the assets file names the asset the restore chose, and each native
binary prints the runtime compiled into it. `aot11` is not part of `--sdk-alone`
([decision 135](0135-a-lane-whose-net-installation-holds-one-sdk.md)), which is unchanged.

**The smoke test holds the application the higher floor reaches, step by step.** `floors` is the host of `net11` on
`net11.0` with the references it had on 2.3.x, and each step is one sentence of the changelog's "Changed":

1. `Microsoft.AspNetCore.OpenApi` 10 referenced, as the package's README asks: the restore fails with `NU1605`, and
   says nothing of EF Core.
2. `Microsoft.EntityFrameworkCore.Relational` 10 referenced by the project itself, then `Microsoft.EntityFrameworkCore`
   10: `NU1605`, each on its own restore.
3. Microsoft's provider for EF Core 10 as the only EF Core reference: the restore and the build pass, with EF Core 11
   under the provider, and the application throws `MissingMethodException` at the provider's first use.
4. The first way out, every reference raised to the 11 line: built and run on the `net11.0` assets.
5. The second way out, the published 2.3.1 packages with EF Core 10 and OpenAPI 10 on `net11.0`: built and run.

The paths of `NU1605` are read, never its sentence, which NuGet translates.

**The changelog said `NU1605` for every such project, and step 3 is not one.** "A `net11.0` project that references
EF Core 10 itself fails to restore with NU1605" holds for a direct reference to EF Core or its Relational package. A
project that has only a provider, which is how most applications reference EF Core, restores with no warning
([KB-069](../knowledge/KB-069-nuget-reports-a-downgrade-for-a-direct-reference-and-not-for-a-provider-s-floor.md)).
The sentence is corrected to what was measured, and the EF Core package's README and guide name the run-time
failure. The correction is to the documents: the measurement is NuGet's and the providers', and this record adds no
check of the provider's version to the package.

Refused:

- **A `net11.0` asset for all four packages now**, so that the issue's sentence holds and the target is in place
  before #210 to #212. Four assemblies that are copies, the Generators tests compiled twice by Metalama for the
  package and not only for its tests, and decision 120's condition set aside for nothing a consumer can observe.
- **The four suites on `net10.0` alone, with the measurement recorded.** The next difference of the .NET 11 runtime
  would be found by hand again, as issue 298 was.
- **Running the `net10.0` test assemblies on .NET 11 by `DOTNET_ROLL_FORWARD`.** It is how the difference was found
  and it needs no second build, but it compiles nothing for `net11.0`, a test cannot say what differs there, and it
  would be a second test step in the workflow where a second target is none.
- **A table of each package's targets in a test.** A new package would need an edit there, which `src/` discovery
  exists to avoid, and a table states the outcome where the test should state the rule.
- **The second way out left to a record.** 2.3.1 is published and does not change, so one measurement would do. But
  what it runs on does change, the SDK and the .NET 11 runtime, and the changelog names this way out for as long as
  2.4.0 is current.

## What runs on which target

| What | `net10.0` | `net11.0` |
|---|---|---|
| The tests of the EF Core and ASP.NET Core packages | every test leg | every test leg, on the `net11.0` asset |
| The tests of the base, Generators, Serilog and Testing packages | every test leg | every test leg, on the `net10.0` asset (this record) |
| The analyzers' tests | run in the compiler, on `net10.0`, with reference assemblies of either line per test | |
| Package validation at pack | against 2.3.1, per target 2.3.1 has | against `net10.0` inside the package (`CP0002`, `PackageValidationTests`) |
| The release's check of the packed packages | an assembly and a dependency group per target (`tools/ReleaseCheck`) | the same |
| Smoke test: `core`, `layered`, `host`, `walkthrough` | built and run | |
| Smoke test: `net11`, a host over a domain project and one web project | | built and run, the chosen asset asserted |
| Smoke test: Native AOT | `aot`, published and run | `aot11`, published and run (this record) |
| Smoke test: `floors` | | the five steps above (this record) |
| Smoke test where the SDK is alone | `layered`, `host`, `walkthrough` built, `layered` run | `net11` built and run |

Not run on `net11.0`, each with its reason:

- **The facts project** (`test/CodoMetis.TypeKit.Facts`). On `net11.0` one fact does not compile and four answer
  differently, each a difference of the 11 line to verify against its source, and a pin has no meaning on two lines
  yet. It is issue #300, which takes over decision 131's sentence.
- **The docs' samples** (`test/CodoMetis.TypeKit.Samples`). They compile against the `net10.0` assets, and the outputs
  they state are EF Core 10's, as the README says. The `net11.0` surface is held a superset by package validation.
- **The walkthrough.** Its page states ASP.NET Core 10's answers, and three of them differ on 11 (KB-062, issue #214).

## Evidence

Measured 2026-11-29 on macOS 27 arm64 with SDK 11.0.100 (runtimes 10.0.15 and 11.0.0), `release/2.4.0` at e638ab5,
packages `2.4.0-preview.1` on Metalama 2027.0.9-preview.

**A `net11.0` asset of the four packages.** In a copy of the tree, each project given `net10.0;net11.0` and packed in
Release: all four build with warnings as errors and the trim and AOT analyzers on, and package validation passes.
The two assemblies of each package, read with `System.Reflection.Metadata`:

| Package | Size, either target | Member references | Definitions | Method bodies | Differing |
|---|---|---|---|---|---|
| `CodoMetis.TypeKit` | 213,504 bytes | 637 | 1,623 | 995 | none |
| `CodoMetis.TypeKit.Generators` | 162,816 bytes | 53 | 555 | 415 | none |
| `CodoMetis.TypeKit.Serilog` | 7,168 bytes | 34 | 11 | 8 | none |
| `CodoMetis.TypeKit.Testing` | 44,032 bytes | 134 | 325 | 157 | none |

What differs is the version of the `System.*` references, 10.0.0.0 and 11.0.0.0. The dependency groups would be the
same, since none of the four references a package whose version a target raises.

**The `net10.0` asset on the .NET 11 runtime.** The four suites built for `net10.0` and started with
`DOTNET_ROLL_FORWARD=LatestMajor`, the test host reporting `net11.0`: Serilog 10 of 10, Testing 67 of 67, Generators
1,647 of 1,647, base 1,120 of 1,125. Of the five, three are the harness: it compiles a consumer against the running
runtime's assemblies and got `CS1701` for the package's 10.0.0.0 references, which an SDK build suppresses and the
harness now does. Two are a real difference: a `Dictionary<Option<string>, int>` is refused by System.Text.Json 11 in
its own words, since its wrapper for a converter typed `object` no longer hands a key on
([KB-070](../knowledge/KB-070-system-text-json-11-asks-no-object-typed-converter-for-a-dictionary-key.md), issue 298).
With `net11.0` in the test projects: base 2,249 (1,125 and 1,124), Testing 134, Serilog 20, Generators 3,294, all
passing.

**Native AOT on `net11.0`.** `--only aot11` against the packed feed passes, 61 assertions, in one to three minutes on this machine: the web
application on `Microsoft.AspNetCore.OpenApi` 11.0.0 and the console application on EF Core 11.0.0, with `dotnet-ef`
11.0.0 writing the compiled model and the precompiled queries, each published as native code, no trim or AOT
warning naming a package or a woven type, and every answer that of `aot` on `net10.0` (61 assertions).
Nothing stops it: the compiled model, the `--nativeaot` precompiled queries and a default `ulong` key's temporary
value all hold on EF Core 11.

**The lower floors**, each a `net11.0` web project on the packed satellites
([KB-069](../knowledge/KB-069-nuget-reports-a-downgrade-for-a-direct-reference-and-not-for-a-provider-s-floor.md) has the
table): `NU1605` for `Microsoft.AspNetCore.OpenApi` 10.0.12, for `Microsoft.EntityFrameworkCore.Relational` 10.0.12
and for `Microsoft.EntityFrameworkCore` 10.0.12; `NU1107` for Npgsql's provider 10.0.3; a restore with no warning
for `Microsoft.EntityFrameworkCore.Sqlite` 10.0.12 and for `.SqlServer` 10.0.12, which then throw
`MissingMethodException` and `TypeLoadException`. `--only floors` passes, 29 assertions, in half a minute.

**Each new assertion, on its seed.**

| Seed | Run | Result |
|---|---|---|
| the feed's ASP.NET Core package requiring `Microsoft.AspNetCore.OpenApi` 10.0.12 on `net11.0` | `--only floors` | stops at the first step: the restore that had to fail succeeded |
| the feed's EF Core package requiring `Microsoft.EntityFrameworkCore.Relational` 10.0.12 on `net11.0` | `--only floors` | the OpenAPI step holds, then it stops: the restore with the Relational package referenced succeeded |
| the feed's two satellites without `lib/net11.0` and its dependency group | `--only aot11` | stops at `dotnet ef dbcontext optimize`, `MissingMethodException` for `ConverterMappingHints`' constructor: issue 285's failure, before the new assertions |
| the smoke test not writing a consumer's target into its project file | `--only aot` | stops at the restore: the template's `net11.0` over OpenAPI 10.0.12, `NU1605` |
| the smoke test creating every consumer on `net10.0`, with that target's versions | `--only aot11` | the six new assertions fail, the chosen asset and the runtime for each application, and the other 55 pass |
| the Serilog package given a `net11.0` target | `PackageTargetTests` | fails for that package: "nothing of it differs there" |
| `CodoMetis.TypeKit.Serilog.Tests` without `net11.0` | `PackageTargetTests` | fails: "does not run on net11.0" |
| a source of the Serilog package under `NET11_0_OR_GREATER` | `PackageTargetTests` | fails: "code for a target it does not build" |

The second way out has no seed: its subject is the published 2.3.1 packages, which nothing here can change.

**Found on the way.** The `aot` consumer failed on any second local run on SDK 11: `dotnet ef` was installed into a
tool manifest, and a manifest's tool is found through a cache in the user's profile that kept the path into the
first run's deleted package cache (issue 297). The tool is installed into a directory of the consumer now.

## Consequences

- Issue #208's goal reads "every package whose code or dependencies differ on `net11.0`", and its "Done when" names
  the facts project's run as issue #300.
- Decision 120's fifth rule is carried out for the tests, package validation, the Native AOT smoke run and the
  consumer on the lower floors. Its first rule's "gets the NU1605 the changelog describes" is narrowed by KB-069 to
  a project that references the package itself.
- Decision 131's "the `net11.0` run of the facts project is #208's" moves to issue #300, and KB-061, KB-062 and
  KB-063 name that issue.
- #210 and #211 add the `net11.0` target to their package in their own pull request, with the reason
  `PackageTargetTests` finds, and the package's tests already run there.
- The pack lane's Consumer and Pack jobs each publish with Native AOT twice and run `floors`: a second publish of
  two applications and five restores more per job.
