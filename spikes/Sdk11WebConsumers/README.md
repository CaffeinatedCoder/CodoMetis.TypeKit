# Spike: does a web consumer of the 2.4.0 previews build on the .NET 11 SDK, whatever else is installed?

**Status: run 2026-11-29, answered.** The measurement [#275](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/issues/275)
still lacked: [the RC3 spike](../Sdk11Rc3Metalama/README.md) measured the 2.3.1 packages on a release candidate, with a
web project that has no OpenAPI package, and the issue's second table used `Microsoft.NET.Sdk` with a framework
reference. Recorded as [KB-066](../../design/knowledge/KB-066-metalama-2027-on-the-net-11-sdk-and-openapi-11.md).

**Question.** On the general availability SDK (11.0.100), with the packages packed from `release/2.4.0`
(`2.4.0-preview.1`, on Metalama 2027.0.9-preview):

1. does a `Microsoft.NET.Sdk.Web` project with the Generators package build where SDK 11 is the only SDK in its .NET
   installation, on `net11.0` and on `net10.0`?
2. does it build with `Microsoft.AspNetCore.OpenApi` 11.0.0, whose source generator no installed SDK can replace, in
   one project and in the layout the ASP.NET Core package's README recommends (the host has OpenAPI and no generators,
   the domain project has the generators)?
3. does what builds run: a route that binds the value object, and the OpenAPI document?
4. what do the published 2.3.1 packages (Metalama 2026.1.30) do in the same cells, and which ways out hold for them?

**Answer: every cell builds and runs on `2.4.0-preview.1`, with no warning.** Twelve cells: SDK 11 alone and SDK 11
with SDK 10 beside it, `net11.0` and `net10.0`, the web SDK alone, one project with OpenAPI, and the host and domain
layout. Neither `LAMA0625` nor `LAMA0617` is reported, so Metalama's compiler (2027.0.6-preview) loads the SDK's
Razor compiler and the OpenAPI package's source generator itself. The fix for #275 is the move to Metalama 2027
([decision 129](../../design/adr/0129-metalama-2027-0-moves-into-2-4-0.md), #173), and it is merged.

**2.3.1 fails as #275 says, on the general availability SDK too, and Metalama 2026.1.32 does not change it.**

- Where SDK 11 is the only SDK, every web project fails with `LAMA0625` for the Razor compiler, on `net10.0` as on
  `net11.0`.
- With `Microsoft.AspNetCore.OpenApi` 11.0.0 it fails with `LAMA0625` for the package's source generator on any
  machine, SDK 10 beside SDK 11 or not, in one project and in the host of the recommended layout.
- With SDK 10 beside SDK 11 and no OpenAPI 11 it builds, with `LAMA0617`.
- Two ways out build in every cell: `PrivateAssets="all"` on the domain project's Generators reference (the host
  then has no Metalama at all), and a direct `Metalama.Framework` 2027.0.9-preview reference beside the 2.3.1
  packages.
- On `net11.0` with OpenAPI 11 neither is enough for 2.3.1: the host builds, and its OpenAPI document answers 500
  ([#286](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/issues/286), fixed in the `net11.0` asset of 2.4.0).

## The projects

- `src/Shop.cs`: `OrderId : IValue<Guid>`. `src/Program.cs`: a host that starts on a free port, binds an `OrderId`
  route parameter, reads its own OpenAPI document and prints `bound=`, `openapi=` and `openapi-component=`.
- `OneProject`: `Microsoft.NET.Sdk.Web` with the Generators package, the ASP.NET Core package and
  `Microsoft.AspNetCore.OpenApi`, compiling both sources. `-p:NoOpenApi=true` leaves the two OpenAPI packages out: the
  web SDK alone, which is the RC3 spike's `WebApp`.
- `Domain` and `Host`: the recommended layout. `Domain` has the Generators package and `Shop.cs`; `Host` is
  `Microsoft.NET.Sdk.Web` with the ASP.NET Core package and `Microsoft.AspNetCore.OpenApi`, references `Domain` and
  compiles `Program.cs`. `-p:PrivateGenerators=true` puts `PrivateAssets="all"` on `Domain`'s Generators reference.
- Every project takes `-p:Tfm=net10.0` (`net11.0` without it), `-p:TypeKit=2.3.1` (`2.4.0-preview.1` without it),
  `-p:OpenApi=V` (11.0.0 on `net11.0` and 10.0.12 on `net10.0` without it) and `-p:MetalamaFramework=V`, a direct
  reference in the project that has the Generators package.

A cell restores from two sources: nuget.org, which `nuget.config` names and which holds 2.3.1, and the folder in
`TYPEKIT_FEED`, which holds the packed preview and which `matrix.sh` adds. Until 2026-12-22 `nuget.config` named both,
and no project here restored without the variable (issue 418). The runs restore into an empty `NUGET_PACKAGES` folder, and the summary prints where each
CodoMetis.TypeKit package of a cell came from: every 2.4.0-preview.1 from the feed, every 2.3.1 from nuget.org.

## Running it

SDK 11 alone is installed side by side with Microsoft's script, leaving `/usr/local/share/dotnet` as it is:

```bash
./dotnet-install.sh --version 11.0.100 --install-dir ~/.dotnet-sdk11-ga --no-path
```

The feed is the solution built in Release and packed (`dotnet pack CodoMetis.TypeKit.slnx -c Release -o <feed>`).

```bash
SDK11_ALONE=~/.dotnet-sdk11-ga/dotnet SDK11_BESIDE=/usr/local/share/dotnet/dotnet \
  TYPEKIT_FEED=<feed> NUGET_PACKAGES=<empty folder> spikes/Sdk11WebConsumers/matrix.sh <out> [filter]
```

`matrix.sh` copies this folder once per cell, builds the cell's project with `UseSharedCompilation=false` and
`-nodeReuse:false`, and runs what built: on the cell's own installation where it has the target's runtime, and on the
other one where it has not (SDK 11 alone has no .NET 10 runtime). It writes `build.log` and `run.log` per cell and
`summary.txt`. It stops no process, so it can run beside other builds.

## Evidence

Measured 2026-11-29 on macOS 27.0.1, arm64. SDK 11.0.100 (runtime 11.0.0), alone in `~/.dotnet-sdk11-ga` and with SDK
10.0.404 and 9.0.321 beside it in `/usr/local/share/dotnet` (runtimes 11.0.0 and 10.0.15). `2.4.0-preview.1` packed
from `release/2.4.0` at 4a68930, which restores `Metalama.Framework` 2027.0.9-preview and `Metalama.Compiler`
2027.0.6-preview. 2.3.1 from nuget.org, which restores `Metalama.Framework` 2026.1.30 and `Metalama.Compiler`
2026.1.20. `Microsoft.AspNetCore.OpenApi` 11.0.0 on `net11.0` and 10.0.12 on `net10.0`.

"Builds and runs" is: build exit 0 with no warning, `bound=200`, and with OpenAPI `openapi=200` and
`openapi-component={"type":"string","format":"uuid"}`.

### 2.4.0-preview.1 (Metalama 2027.0.9-preview)

| Project | SDK 11 alone, `net11.0` | SDK 11 alone, `net10.0` | SDK 10 beside, `net11.0` | SDK 10 beside, `net10.0` |
|---|---|---|---|---|
| Web SDK, Generators, no OpenAPI | builds and runs | builds and runs | builds and runs | builds and runs |
| One project: Generators and OpenAPI | builds and runs | builds and runs | builds and runs | builds and runs |
| Host with OpenAPI, Domain with Generators | builds and runs | builds and runs | builds and runs | builds and runs |

### 2.3.1 (Metalama 2026.1.30)

| Project | SDK 11 alone, `net11.0` | SDK 11 alone, `net10.0` | SDK 10 beside, `net11.0` | SDK 10 beside, `net10.0` |
|---|---|---|---|---|
| Web SDK, Generators, no OpenAPI | fails: `LAMA0625` (Razor) | fails: `LAMA0625` (Razor) | builds and runs, `LAMA0617` twice | builds and runs, `LAMA0617` |
| One project: Generators and OpenAPI | fails: `LAMA0625` (OpenAPI, Razor) | fails: `LAMA0625` (Razor) | fails: `LAMA0625` (OpenAPI) | builds and runs, `LAMA0617` |
| Host with OpenAPI, Domain with Generators | fails: `LAMA0625` (OpenAPI, Razor) | fails: `LAMA0625` (Razor) | fails: `LAMA0625` (OpenAPI) | builds and runs, `LAMA0617` |
| The same, `PrivateAssets="all"` on Domain's Generators reference | builds; document 500 | builds and runs | builds; document 500 | builds and runs |
| One project, with `Metalama.Framework` 2027.0.9-preview | builds; document 500 | builds and runs | builds; document 500 | builds and runs |
| Host and Domain, with `Metalama.Framework` 2027.0.9-preview in Domain | builds; document 500 | builds and runs | builds; document 500 | builds and runs |
| One project, with `Metalama.Framework` 2026.1.32 (compiler 2026.1.21) | fails: `LAMA0625` (OpenAPI, Razor) | not run | fails: `LAMA0625` (OpenAPI) | not run |
| Web SDK, no OpenAPI, with `Metalama.Framework` 2026.1.32 | fails: `LAMA0625` (Razor) | not run | not run | not run |

The cells with a way out report no warning. "Document 500" is `bound=200` and `openapi=500`: 2.3.1's ASP.NET Core
package on `Microsoft.OpenApi` 3, which is #286 and no part of this failure.

The diagnostics, as reported for 2.3.1:

- `error LAMA0625`: Analyzer 'Microsoft.CodeAnalysis.Razor.Compiler.dll' from .NET SDK 11.0.100 requires Roslyn
  5.12.0.0, newer than the Roslyn 5.9.0.0 bundled with Metalama Compiler. Metalama searched all .NET SDKs installed on
  this machine for a compatible older version of 'Microsoft.CodeAnalysis.Razor.Compiler.dll', but none qualifies.
  [...] Installed SDKs found: 11.0.100.
- `error LAMA0625`: Analyzer 'Microsoft.AspNetCore.OpenApi.SourceGenerators.dll' from .NET SDK (unknown) requires
  Roslyn 5.11.0.0, newer than the Roslyn 5.9.0.0 bundled with Metalama Compiler. [...] With SDK 10 beside:
  Installed SDKs found: 11.0.100, 10.0.404, 9.0.321.
- `warning LAMA0617`: Analyzer 'Microsoft.CodeAnalysis.Razor.Compiler.dll' from .NET SDK 11.0.100 requires Roslyn
  5.12.0.0 [...] Metalama supplied a compatible version of 'Microsoft.CodeAnalysis.Razor.Compiler.dll' from .NET SDK
  10.0.404 instead.
- `warning LAMA0617`, on `net11.0` only: Analyzer 'Microsoft.AspNetCore.App.Analyzers.dll' from .NET SDK (unknown)
  requires Roslyn 5.11.0.0 [...] Metalama supplied a compatible version of 'Microsoft.AspNetCore.App.Analyzers.dll'
  from .NET SDK 10.0.401 instead. It is reported where SDK 11 is alone too, beside the error: this one Metalama's
  compiler package carries itself.
- `warning CS8034`, where SDK 11 is alone and the target is `net11.0`: Unable to load Analyzer assembly
  `metalama.compiler/2026.1.20/sdkAnalyzers/Microsoft.AspNetCore.Razor.Utilities.Shared.dll`.

So `LAMA0617` and `LAMA0625` are one condition seen from two installations: where 2.3.1 builds with `LAMA0617` for the
Razor compiler beside an SDK 10, it fails with `LAMA0625` for the Razor compiler without one. That is what the consumer
smoke test reads on a machine with several SDKs (below).

### `Microsoft.AspNetCore.OpenApi` 11.0.0 in a `net10.0` project is no cell

The package has a `lib/net11.0` folder only. A `net10.0` project still restores it, since its `build` folder and its
analyzer fit any target, and then has the source generator and no library:

- without Metalama in the project (the host of the layout with `PrivateAssets="all"`), the compiler says `CS0234`,
  "The type or namespace name 'OpenApi' does not exist in the namespace 'Microsoft'";
- with `2.4.0-preview.1` in the project, the build fails with `MSB6006`, "csc.dll exited with code 1", and no
  diagnostic at all (Metalama's compiler 2027.0.6-preview, SDK 11 alone).

A `net10.0` project references the 10 line, which the ASP.NET Core package's README says.

### The consumer smoke test, clean and seeded

`tools/ConsumerSmokeTest` gained the `net11` consumer: a domain project with the Generators package, a host that
reaches it and has OpenAPI 11.0.0 and EF Core 11.0.0, and one web project with everything, all on `net11.0`. Every
web consumer's build is also read for `LAMA0617`.

| Run, on the machine with SDK 10 beside SDK 11 | Result |
|---|---|
| `--only net11`, the packed feed | passes, 32 assertions |
| `--only net11`, the feed with the Generators package's `Metalama.Framework` dependency put back to 2026.1.30 | fails: `dotnet build` of the host, `LAMA0625` for `Microsoft.AspNetCore.OpenApi.SourceGenerators.dll` |
| `--only host` and `--only walkthrough` (`net10.0`), the same seeded feed | each builds and fails one assertion: `LAMA0617` for the Razor compiler is in the build's output |

The seed is the packed `CodoMetis.TypeKit.Generators.2.4.0-preview.1.nupkg` with one line of its nuspec changed and
zipped again, so the rest of the feed is what the working tree packs.

Where SDK 11 is the only SDK (`PATH` and `DOTNET_ROOT` on `~/.dotnet-sdk11-ga`):

- the smoke test's own dll does not start: it targets `net10.0` and that installation has no .NET 10 runtime. With
  `DOTNET_ROLL_FORWARD=Major` it starts;
- `--only net11` then passes, 32 assertions;
- `--only host` and `--only walkthrough` stop at `dotnet new classlib --framework net10.0`: SDK 11's templates offer
  `net11.0`, `netstandard2.0` and `netstandard2.1`, so the `net10.0` consumers cannot be created there as they are.

Both are what the lane of [#281](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/issues/281) has to settle.

## Limits

- This machine has a Metalama licensing file with an entry for 2027.0, so the 2027 cells say nothing about a build
  without a license. CI has none, and runs the smoke test's `net11` consumer.
- macOS arm64 and the command line only. Linux and Windows are CI's, through the smoke test. No IDE, no Razor Pages,
  no Blazor: the `layered` consumer of the smoke test has a Razor component, on `net10.0`.
- An SDK 11 container image holds one SDK and is the "alone" column by construction; it was not run.
- Not measured for 2.3.1: `PrivateAssets="all"` where the host declares a value object of its own. It then has no
  generator, which CMTK0002 reports.
