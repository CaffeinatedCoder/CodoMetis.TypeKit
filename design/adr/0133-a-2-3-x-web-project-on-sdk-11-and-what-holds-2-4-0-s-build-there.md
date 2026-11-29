# 0133. What a 2.3.x web project needs on SDK 11, and the smoke test holds 2.4.0's build there with the SDK alone

Date: 2026-11-29
Status: accepted

Context: 2026-11-29, issue #275; amends the last rule of [decision 129](0129-metalama-2027-0-moves-into-2-4-0.md),
"2.3.x is the line below the ceiling", which says a 2.3.x web project on a machine with only SDK 11 needs "SDK 10
installed beside SDK 11, or a direct `Metalama.Framework` 2027 reference", and that "2.4.0's changelog names both".
Two measurements since then changed what is true. On 2026-11-28 the issue found that with
`Microsoft.AspNetCore.OpenApi` 11.0.0 an SDK 10 beside SDK 11 is no way out, and that `PrivateAssets="all"` on the
domain project's Generators reference is one. On 2026-11-29 the packages of `release/2.4.0` were measured on the
general availability SDK for the first time ([KB-066](../knowledge/KB-066-metalama-2027-on-the-net-11-sdk-and-openapi-11.md)):
every web consumer builds. So the fix is merged, with [decision 130](0130-2-4-0-is-published-as-previews-on-the-current-metalama-2027-preview.md)'s
move to the Metalama 2027 preview, and what was left to decide is what the documents say and what keeps it fixed.

## Decision

**The documents name two ways out for 2.3.x, and an SDK 10 beside SDK 11 only for what it does.** The changelog
section of every 2.4.0 version and the Generators README's "Build errors" say:

- `PrivateAssets="all"` on the domain project's Generators reference, where the web project declares no value
  object of its own. Metalama then never compiles the web project.
- A direct `Metalama.Framework` 2027 reference beside the 2.3.x packages.
- An SDK 10 beside SDK 11 helps a web project that does not reference `Microsoft.AspNetCore.OpenApi` 11, and
  nothing else: that package's source generator comes from NuGet, and no installed SDK has an older one.
- On `net11.0` with OpenAPI 11 the answer is 2.4.0. 2.3.x builds there by either way out and then answers 500 for
  the OpenAPI document (#286).

**The consumer smoke test holds the build, on any runner.** Its `net11` consumer builds and runs, on `net11.0` with
`Microsoft.AspNetCore.OpenApi` 11.0.0 and EF Core 11.0.0, the two layouts the issue measured: a host that reaches
the Generators package through its domain project, and one web project with everything. A Generators package on a
Metalama whose Roslyn is older than that source generator's fails it with `LAMA0625` whatever SDKs are installed.
And every web consumer's build, the `net10.0` ones included, is read for `LAMA0617`: on a machine with several SDKs
that warning for the Razor compiler is the condition that is `LAMA0625` where SDK 11 is alone (KB-066), so a build
without it does not depend on what else is installed.

**The lane with only SDK 11 installed stays a condition of the tag** (decision 129, #281), and of the first
published preview (decision 130). What it adds to the above is the installation itself: Metalama's search for an
older SDK with nothing to find. The warning is a proxy that holds while Metalama reports what it borrows; a version
that borrowed without saying so, or an analyzer the compiler package carries itself and fails to load (the `CS8034`
of 2026.1 on SDK 11), shows only there. It also runs on Linux, in the image a consumer's build uses.

**A claim in `claims.json` is not added.** A claim names a public member and a test class. This promise is about a
build, has neither, and is held by the smoke test, which CI runs on every change the pack reaches.

Refused:

- **Keeping "SDK 10 beside SDK 11" as a way out without the condition.** It fails the layout the ASP.NET Core
  package's README recommends as soon as the host references OpenAPI 11.
- **Telling a 2.3.x consumer on OpenAPI 11 only how to make the build pass.** The document then answers 500, which
  is quieter than the build error it replaced.
- **Installing an SDK from the smoke test to make its own SDK-11-only installation.** A download in every run, and
  the lane of #281 is where an installation is chosen.
- **Working around `Microsoft.AspNetCore.OpenApi` 11.0.0 in a `net10.0` project**, which Metalama's compiler
  2027.0.6-preview fails with no diagnostic (KB-066). The package has no `net10.0` library, the ASP.NET Core
  package's README names the line each target needs, and the compiler is not this repository's.

## Evidence

[spikes/Sdk11WebConsumers](../../spikes/Sdk11WebConsumers/README.md), measured 2026-11-29 on macOS arm64 with SDK
11.0.100, alone in its .NET installation and with SDK 10.0.404 and 9.0.321 beside it:

| Web consumer | `2.4.0-preview.1` (Metalama 2027.0.9-preview), packed from 4a68930 | 2.3.1 (Metalama 2026.1.30), SDK 11 alone | 2.3.1, SDK 10 beside SDK 11 |
|---|---|---|---|
| `net11.0`, no OpenAPI | builds and runs | `LAMA0625` (Razor) | builds, `LAMA0617` twice |
| `net11.0`, OpenAPI 11.0.0, one project | builds and runs | `LAMA0625` (OpenAPI, Razor) | `LAMA0625` (OpenAPI) |
| `net11.0`, OpenAPI 11.0.0, host and domain | builds and runs | `LAMA0625` (OpenAPI, Razor) | `LAMA0625` (OpenAPI) |
| `net10.0`, no OpenAPI | builds and runs | `LAMA0625` (Razor) | builds, `LAMA0617` |
| `net10.0`, OpenAPI 10.0.12, one project | builds and runs | `LAMA0625` (Razor) | builds, `LAMA0617` |
| `net10.0`, OpenAPI 10.0.12, host and domain | builds and runs | `LAMA0625` (Razor) | builds, `LAMA0617` |

The preview column is the same in both installations, with no warning. For 2.3.1, `PrivateAssets="all"` and a
direct `Metalama.Framework` 2027.0.9-preview reference each build in all four installations and targets, with no
warning; on `net11.0` with OpenAPI 11.0.0 the document then answers 500. `Metalama.Framework` 2026.1.32 fails as
2026.1.30 does.

The guards, each shown to fail. The seed is the packed feed with the Generators package's `Metalama.Framework`
dependency put back to 2026.1.30, run on the machine with SDK 10 beside SDK 11:

| Smoke test run | Packed feed | Seeded feed |
|---|---|---|
| `--only net11` | passes | `dotnet build` of the host fails, `LAMA0625` for `Microsoft.AspNetCore.OpenApi.SourceGenerators.dll` |
| `--only host` (`net10.0`) | passes | builds, and the `LAMA0617` assertion fails |
| `--only walkthrough` (`net10.0`) | passes | builds, and the `LAMA0617` assertion fails |

Not measured: Linux and Windows (CI's, on the pull request), and a build with no Metalama license (this machine
holds one; CI has none).

## Consequences

- #275's tables say what is true on the general availability SDK. It closes with the release that ships the fix.
- The `net11` consumer is the first that installs the satellites' `net11.0` assets, and it asserts which asset the
  restore chose. #208 keeps the consumer that holds the lower satellite versions (NU1605) and the Native AOT run
  per target.
- #281 has two things to settle that this found: the smoke test's dll targets `net10.0` and does not start where
  SDK 11 is alone without `DOTNET_ROLL_FORWARD=Major`, and SDK 11's templates refuse `--framework net10.0`, so the
  `net10.0` consumers cannot be created there as `NewProject` creates them.
- A new Metalama preview is taken as decision 130 says, and the smoke test it runs now includes these builds.
