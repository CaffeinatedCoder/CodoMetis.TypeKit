---
verified: 2026-12-21
pins:
  - external .NET-SDK 11.0.100
  - external Metalama.Framework 2026.1.34
  - external Metalama.Framework 2027.0.13-rc
source: spikes/Sdk11Rc3Metalama, measured 2026-10-31 on macOS arm64 with the published CodoMetis.TypeKit and CodoMetis.TypeKit.Generators 2.3.1, against SDK 11.0.100-rc.3.26522.148 and 11.0.100-rc.1.26425.128, each alone in its .NET installation, and RC3 with SDK 10.0.403 beside it; re-read 2026-11-30 with the same rows on SDK 11.0.100 alone in its installation and beside SDK 10.0.404, with Metalama.Framework 2026.1.30 (from the 2.3.1 packages), 2026.1.33 and 2027.0.9-preview; re-read 2026-12-03 in the same two installations with Metalama.Framework 2026.1.34 and 2027.0.10-preview; re-read 2026-12-09 with Metalama.Framework 2027.0.12-rc on SDK 11.0.100 alone in its installation and on SDK 11.0.101 beside SDK 10.0.404; re-read 2026-12-21 with Metalama.Framework 2027.0.13-rc in the same two installations
turned-on: decision 120 (a net11.0 target in 2.4.0 on Metalama 2026.1, and Metalama 2027.0 in 2.5.0), and the RC3 part of issue 170
test: none, a measurement of SDKs and compilers that CI does not install; the spike's run.sh and web-matrix.sh repeat it
---

# KB-060. Metalama 2026.1 weaves a `net11.0` project on SDK 11 RC3 at C# 14, and a web project fails when SDK 11 is the only SDK

On SDK 11.0.100-rc.3, with the 2.3.1 packages (`Metalama.Framework` 2026.1.30, `Metalama.Compiler` 2026.1.20):

- A `net11.0` console project with a value object builds, weaves and runs: `From`, `Parse` and a JSON round trip.
  No warning.
- `#error version` names Metalama's compiler 2026.1.20 at language version 14.0. `Metalama.Framework` 2026.1.31
  (compiler 2026.1.21) is at 14.0 too.
- A `union` declared in the project fails with `CS0106`, `CS1001` and `CS8803`; a `switch` over a union returned by
  a `net11.0`-only library fails with `CS8652` ("unions ... in Preview"); holding that union builds. Without Metalama
  both compile.
- A direct `Metalama.Framework` 2027.0.5-preview reference beside the 2.3.1 packages: compiler 2027.0.5-preview at
  15.0, the value object woven, and both union cases build and run.
- One project on `net10.0;net11.0` with that 2027 reference and no `LangVersion`: `net10.0` compiles at 14.0 and
  `net11.0` at 15.0. A union under `#if NET11_0_OR_GREATER`, or in a file removed from `net10.0` by a conditional
  `Compile Remove`, builds on both targets, and the value object is generated and runs on both. With 2026.1 both
  targets compile at 14.0 and either union fails on `net11.0`.

The first four are the RC1 results of decision 120, unchanged; decision 120 did not measure the multi-targeted project.

**A web project (`Microsoft.NET.Sdk.Web`) on Metalama 2026.1 fails with `LAMA0625` when SDK 11 is the only SDK in
its .NET installation**, on RC1 and on RC3, with 2026.1.31, and for a `net10.0` project as for a `net11.0` one. The SDK 11 Razor compiler needs Roslyn 5.11 (RC1) or
5.12 (RC3), Metalama 2026.1 bundles 5.9, and Metalama finds no older SDK in that installation to take a compatible
Razor compiler from ("Installed SDKs found: 11.0.100"). With SDK 10.0.403 in the same installation the build passes
with two `LAMA0617` warnings (the ASP.NET analyzers from SDK 10.0.401, the Razor compiler from SDK 10.0.403).
Metalama 2027.0.5-preview builds the web project with neither. Pinned to SDK 10.0.403, `net10.0`, both versions build
it with no warning.

The general availability SDK, `Microsoft.AspNetCore.OpenApi` 11 and Metalama 2027.0.9-preview are
[KB-066](KB-066-metalama-2027-on-the-net-11-sdk-and-openapi-11.md). Not measured here: Linux and Windows, an IDE, a Razor Pages or Blazor project, and any
2027 build without a Metalama license on the machine (this machine has a license entry for 2027.0).

**Re-read 2026-11-30 on the general availability SDK, 11.0.100, every row holds at the newest versions.**
`Metalama.Framework` 2026.1.33 brings `Metalama.Compiler` 2026.1.22, still at language version 14.0: the value object
is woven and runs, a declared union fails with `CS0106`, `CS1001` and `CS8803`, a `switch` over a library's union with
`CS8652`. 2027.0.9-preview (compiler 2027.0.6-preview) is at 15.0 and builds and runs both union rows and the
multi-targeted project, at 14.0 on `net10.0` and 15.0 on `net11.0`. The web project with 2026.1.30 and 2026.1.33
fails with `LAMA0625` for the Razor compiler where SDK 11.0.100 is alone ("Installed SDKs found: 11.0.100") and
builds with two `LAMA0617` beside SDK 10.0.404; with 2027.0.9-preview it builds in both with no warning.

**Re-read 2026-12-03 for 2.4.0-preview.3, every row holds at the newest versions**, on SDK 11.0.100 alone in its
installation and beside SDK 10.0.404. `Metalama.Framework` 2026.1.34 brings `Metalama.Compiler` 2026.1.22, as
2026.1.33 did, at language version 14.0: the value object is woven and runs, a declared union fails with `CS0106`,
`CS1001` and `CS8803`, a `switch` over a library's union with `CS8652`, and holding that union builds.
2027.0.10-preview brings compiler 2027.0.7-preview, at 15.0: it builds and runs both union rows and the
multi-targeted project, at 14.0 on `net10.0` and 15.0 on `net11.0`. The web project with 2026.1.34 fails with
`LAMA0625` for the Razor compiler where SDK 11.0.100 is alone and builds with `LAMA0617` beside SDK 10.0.404; with
2027.0.10-preview it builds in both with no warning (KB-066).

**Re-read 2026-12-09 for 2.4.0-preview.4, every 2027 row holds at 2027.0.12-rc**, the first release candidate,
which brings `Metalama.Compiler` 2027.0.8-rc, at language version 15.0. It builds and runs both union rows and the
multi-targeted project, at 14.0 on `net10.0` and 15.0 on `net11.0`, and the web project builds on `net11.0` and on
`net10.0` with no warning. That holds on SDK 11.0.100 alone in its installation and on SDK 11.0.101 beside SDK
10.0.404, since the machine's default installation now has 11.0.101 in place of 11.0.100. The 2026.1 rows are not
re-run: 2026.1.34 is still the newest 2026.1.

**Re-read 2026-12-21 for 2.4.0-preview.5, every 2027 row holds at 2027.0.13-rc**, which brings `Metalama.Compiler`
2027.0.9-rc, at language version 15.0 on `net11.0` and 14.0 on `net10.0`. Both union rows and the multi-targeted
project build and run, and the web project builds on `net11.0` and on `net10.0` with no warning, on SDK 11.0.100 alone
in its installation and on SDK 11.0.101 beside SDK 10.0.404. The 2026.1 rows are not re-run: 2026.1.34 is still the
newest 2026.1.
