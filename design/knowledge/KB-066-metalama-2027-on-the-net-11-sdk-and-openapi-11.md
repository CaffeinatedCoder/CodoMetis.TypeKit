---
verified: 2026-12-21
pins:
  - external .NET-SDK 11.0.100
  - external Metalama.Framework 2027.0.13-rc
  - external Metalama.Framework 2026.1.34
  - external Microsoft.AspNetCore.OpenApi 11.0.1
source: spikes/Sdk11WebConsumers, measured 2026-11-29 on macOS arm64 against SDK 11.0.100, alone in its .NET installation and with SDK 10.0.404 and 9.0.321 beside it, with CodoMetis.TypeKit 2.4.0-preview.1 packed from release/2.4.0 at 4a68930 and the published 2.3.1; re-read 2026-11-30 with the 2.3.1 packages and a direct Metalama.Framework 2026.1.33 reference, in the same two installations; re-read 2026-12-03 there with the packages packed from release/2.4.0 on Metalama.Framework 2027.0.10-preview, and the 2.3.1 packages with a direct 2027.0.10-preview or 2026.1.34 reference; re-read 2026-12-09 with the packages packed from release/2.4.0 on Metalama.Framework 2027.0.12-rc and the 2.3.1 packages with a direct 2027.0.12-rc reference, on SDK 11.0.100 alone and SDK 11.0.101 beside SDK 10.0.404; re-read 2026-12-21 with the packages packed on Metalama.Framework 2027.0.13-rc and the 2.3.1 packages with a direct 2027.0.13-rc reference, in the same two installations
turned-on: issue 275 and decision 133 (what a 2.3.x web project needs on SDK 11, and what holds 2.4.0's build there)
test: none, a measurement of .NET installations CI does not have; the consumer smoke test's net11 consumer builds the OpenAPI 11 rows on every pack, and reads every web consumer's build for LAMA0617
---

# KB-066. Metalama 2027.0.9-preview builds a web project on SDK 11.0.100 with nothing borrowed, and Metalama 2026.1 fails on `Microsoft.AspNetCore.OpenApi` 11 whatever SDKs are installed

On SDK 11.0.100, the general availability build, an analyzer or source generator a web project loads needs this
Roslyn: the SDK's Razor compiler 5.12.0.0, the SDK's ASP.NET analyzers 5.11.0.0, and the source generator in the
`Microsoft.AspNetCore.OpenApi` 11.0.0 package 5.11.0.0. `Metalama.Compiler` 2026.1.20 and 2026.1.21 bundle 5.9.0.0.

**With `Metalama.Framework` 2027.0.9-preview (`Metalama.Compiler` 2027.0.6-preview)** a `Microsoft.NET.Sdk.Web`
project that has the Generators package, directly or through a project reference, builds with no `LAMA0617` and no
`LAMA0625`: where SDK 11 is the only SDK in the .NET installation and with SDK 10.0.404 beside it, on `net11.0` and
on `net10.0`, with `Microsoft.AspNetCore.OpenApi` 11.0.0 (10.0.12 on `net10.0`) and without it. What it builds runs:
the value object binds as a route parameter and is a `uuid` component of the OpenAPI document. That holds for the
2.4.0-preview.1 packages and for the 2.3.1 packages with a direct `Metalama.Framework` 2027.0.9-preview reference.

**With Metalama 2026.1** (2026.1.30, which 2.3.1 restores, and 2026.1.32):

- SDK 11 the only SDK: every web project fails with `LAMA0625` for `Microsoft.CodeAnalysis.Razor.Compiler.dll`, on
  `net10.0` as on `net11.0`. KB-060's finding, unchanged on the general availability SDK.
- SDK 10.0.404 beside SDK 11: the same project builds, with `LAMA0617` for the Razor compiler ("Metalama supplied a
  compatible version ... from .NET SDK 10.0.404"), and on `net11.0` a second one for
  `Microsoft.AspNetCore.App.Analyzers.dll`. So `LAMA0617` for the Razor compiler on a machine with several SDKs is the
  same condition as `LAMA0625` on a machine with one.
- `Microsoft.AspNetCore.OpenApi` 11.0.0 referenced: `LAMA0625` for `Microsoft.AspNetCore.OpenApi.SourceGenerators.dll`,
  with SDK 10 beside SDK 11 as without. The generator comes from the NuGet package ("from .NET SDK (unknown)"), so
  no installed SDK has an older one. It fails the host of a layout whose domain project has the Generators package,
  since the package reaches the host through the project reference.
- `PrivateAssets="all"` on the domain project's Generators reference keeps Metalama out of the host, which then
  builds in every one of these installations.

**Re-read 2026-11-30 with `Metalama.Framework` 2026.1.33 (`Metalama.Compiler` 2026.1.22, still Roslyn 5.9.0.0),
each 2026.1 finding holds.** Where SDK 11 is alone, a web project fails with `LAMA0625` for the Razor compiler on
`net11.0` and on `net10.0`; beside SDK 10.0.404 it builds with `LAMA0617` and runs; with `Microsoft.AspNetCore.OpenApi`
11.0.0 the one project and the split layout's host fail with `LAMA0625` for its source generator, beside SDK 10 as
alone. The 2.3.1 packages' own 2026.1.30 gave the same answers that day. No 2026.1 patch supports Roslyn 5.11.

**`Microsoft.AspNetCore.OpenApi` 11.0.0 restores into a `net10.0` project and gives it no library.** The package has
`lib/net11.0` only; its `build` folder and analyzer fit any target. The compiler then reports `CS0234` for
`Microsoft.OpenApi`, and Metalama's compiler 2027.0.6-preview exits with code 1 and no diagnostic (`MSB6006`).

**An installation with SDK 11 alone has no `net10.0` templates and no .NET 10 runtime.** `dotnet new classlib
--framework net10.0` is refused ("net11.0", "netstandard2.0" and "netstandard2.1" are the values), and a `net10.0`
tool starts only with `DOTNET_ROLL_FORWARD=Major`. A `net10.0` project still builds there, from the targeting pack
NuGet restores.

**Re-read 2026-12-03 for 2.4.0-preview.3, with `Metalama.Framework` 2027.0.10-preview (`Metalama.Compiler`
2027.0.7-preview) and 2026.1.34 (`Metalama.Compiler` 2026.1.22, still Roslyn 5.9.0.0), each finding holds but one.**
The packages packed from `release/2.4.0` on 2027.0.10-preview build the three web layouts with no warning, alone and
beside SDK 10.0.404, on `net11.0` and on `net10.0`, and each runs: `bound=200`, and with OpenAPI the `uuid`
component. The 2.3.1 packages with a direct 2027.0.10-preview reference build in all four the same. With 2026.1.34,
where SDK 11 is alone every web project fails with `LAMA0625` for the Razor compiler; beside SDK 10.0.404 it builds
with `LAMA0617` and runs; with `Microsoft.AspNetCore.OpenApi` 11.0.0 the one project and the split layout's host fail
with `LAMA0625` for its source generator, beside SDK 10 as alone. What changed: for `Microsoft.AspNetCore.OpenApi`
11.0.0 in a `net10.0` project, compiler 2027.0.7-preview reports `CS0234` and `CS0246` and the build fails on those,
with no `MSB6006`.

**Re-read 2026-12-09 for 2.4.0-preview.4, with `Metalama.Framework` 2027.0.12-rc (`Metalama.Compiler`
2027.0.8-rc), each 2027 finding holds.** The packages packed from `release/2.4.0` on the RC build the three web
layouts with no warning, on SDK 11.0.100 alone and on SDK 11.0.101 beside SDK 10.0.404 (the default installation's
11.0.100 became 11.0.101), on `net11.0` and on `net10.0`, and each runs: `bound=200`, and with OpenAPI the `uuid`
component. The 2.3.1 packages with a direct 2027.0.12-rc reference build in all four with no warning; on `net10.0`
they run with the `uuid` component, and on `net11.0` with OpenAPI 11.0.0 the document answers 500, as it did with
2027.0.10-preview on the same day: 2.3.1's ASP.NET Core package and OpenAPI 11 (decision 133), not Metalama.
`Microsoft.AspNetCore.OpenApi` 11.0.0 in a `net10.0` project fails on `CS0234` and `CS0246`, as at 2027.0.10-preview.
The 2026.1 rows are not re-run: 2026.1.34 is still the newest 2026.1.

**Re-read 2026-12-21 for 2.4.0-preview.5, with `Metalama.Framework` 2027.0.13-rc (`Metalama.Compiler`
2027.0.9-rc), each 2027 finding holds.** The packages packed on it build the three web layouts with no warning, on SDK
11.0.100 alone and on SDK 11.0.101 beside SDK 10.0.404, on `net11.0` and on `net10.0`, and each runs: `bound=200`, and
with OpenAPI the `uuid` component. The 2.3.1 packages with a direct 2027.0.13-rc reference build the one project and
the split layout in all four with no warning; the document has the `uuid` component on `net10.0` and answers 500 on
`net11.0` with OpenAPI 11.0.0, as before (decision 133). `Microsoft.AspNetCore.OpenApi` 11.0.0 in a `net10.0` project
fails on `CS0234` and `CS0246`. The 2026.1 rows are not re-run: 2026.1.34 is still the newest 2026.1.

Not measured: Linux and Windows (CI runs the smoke test's consumers there, beside other SDKs), an SDK 11 container
image, an IDE, a Razor Pages or Blazor project, and a 2027 build without a Metalama license on the machine (this
machine has a license entry for 2027.0; CI has none).

**`Microsoft.AspNetCore.OpenApi` 11.0.1, re-read 2026-12-09 with `spikes/Sdk11WebConsumers`, changes none of it.** Its
source generator still requires Roslyn 5.11.0.0. On `net11.0` with OpenAPI 11.0.1, the published 2.4.0-preview.3
(`Metalama.Framework` 2027.0.10-preview, `Metalama.Compiler` 2027.0.7-preview) builds the one project and the split
layout's host with no warning on SDK 11.0.101 beside SDK 10.0.404, and the one project on SDK 11.0.100 alone, and each
runs: `bound=200`, the `uuid` component. The 2.3.1 packages fail the one project with `LAMA0625` for the package's
generator, beside SDK 10 as before, and with `PrivateAssets="all"` on the domain project's Generators reference the
host builds and its document answers 500 (decision 133). The Metalama pins are re-read apart, for 2027.0.12-rc (issue
393).
