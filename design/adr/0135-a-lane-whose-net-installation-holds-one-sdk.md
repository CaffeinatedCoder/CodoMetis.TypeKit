# 0135. A job of the pack lane builds the consumers where the pinned SDK is alone in its .NET installation, behind a control that asks Metalama

Date: 2026-11-29
Status: accepted

Context: 2026-11-29, issue #281; carries out the condition [decision 129](0129-metalama-2027-0-moves-into-2-4-0.md)
added for 2.4.0, "a lane whose .NET installation holds SDK 11 and nothing else, with a web consumer", which
[decision 130](0130-2-4-0-is-published-as-previews-on-the-current-metalama-2027-preview.md) made a condition of the
first preview, and amends the lanes of [decision 113](0113-ci-runs-the-lanes-a-change-can-affect.md).
[Decision 133](0133-a-2-3-x-web-project-on-sdk-11-and-what-holds-2-4-0-s-build-there.md) left it two findings: the
smoke test's dll targets `net10.0` and does not start where SDK 11 is alone, and SDK 11's templates refuse
`--framework net10.0`. What no job held was the installation itself. Every job ran `actions/setup-dotnet`, which
installs the pinned SDK into the runner's own installation, beside the SDKs its image has. There Metalama's compiler
can take an analyzer it cannot load from an older SDK, so a build that fails only where there is none (`LAMA0625`,
which the 2.3.1 packages give a web project on SDK 11, #275) passes with a warning or with nothing.

## Decision

**The installation is a directory of its own on a hosted runner.** The `sdk-alone` job of `dotnet.yml` writes
`DOTNET_INSTALL_DIR=$RUNNER_TEMP/dotnet-alone` to the job's environment before `actions/setup-dotnet`, which
installs the SDK of `global.json` there, puts the directory first on `PATH` and sets `DOTNET_ROOT` to it. The version
is `global.json`'s, as in every other job.

**The smoke test refuses an installation it cannot vouch for.** Its `--sdk-alone` run reads `dotnet --list-sdks` and
stops unless it lists one SDK, and stops when the `dotnet` on `PATH` cannot satisfy `global.json`, where every other
run falls back to the installer's ([decision 105](0105-every-tool-is-built-in-the-session-s-checkout.md)). An image
or an action that starts putting SDKs side by side then fails the job. Without the refusal it would become a second
Consumer job, and pass.

**A control asks Metalama, on every run.** `dotnet --list-sdks` is what the host finds. What decides a build is
what Metalama's search finds, which nothing documents. So before any consumer, the run creates a web project on the
published 2.3.1 packages, whose Metalama 2026.1 compiles with an older Roslyn than SDK 11's Razor compiler needs, and
builds it. It must fail with `LAMA0625` for the Razor compiler, and the message must list the one SDK ("Installed
SDKs found: 11.0.100."). If it builds, Metalama found an older SDK, and the run stops: no build after it could fail
the way the job is there for. This is the seed issue #281 names, "it fails on the packages as 2.3.1 ships them", kept
as a standing part of the job.

**It builds the consumers Metalama compiles, and runs those whose runtime the installation has.** `layered`
(with its Razor component), `host`, `walkthrough` and `net11`. The `net11` consumers, a host over a domain project
and one web project with everything, are built and run, and held to the assertions of any other run. The `net10.0`
ones are built, and their package graphs and the `LAMA0617` reading are asserted. They are not run: SDK 11 brings the
.NET 11 runtime and no other. Their runs are the Pack and Consumer jobs', on a runner that has a .NET 10 runtime,
where the same build is read for `LAMA0617`. `core` has no Metalama, and `aot` stops there at `dotnet ef` 10, after
its web application is published and run as native code; neither is part of the run.

**A job of the pack lane, not a lane of its own.** It needs the changes job alone, runs when `pack` is selected,
starts beside the test legs, and the gate judges it as it judges Pack and Consumer. The paths that can change its
answer are the pack lane's: the packages, the smoke test, the build files and the workflows. `release.yml` calls
`dotnet.yml`, so the release runs it with every other lane before `verify`, and `release.yml` is unchanged. It packs
its own feed, as the Consumer job does, so the solution is built in that installation too.

**Every consumer is created from the SDK's template, with its target written into the project file.** `dotnet new
--framework` offers the targets of the SDKs in the installation, so one consumer was created two ways, by what else
the machine has. And the tool's project sets `RollForward` to `Major`, so its `net10.0` dll starts on the next major
runtime where there is no .NET 10.

Refused:

- **The SDK container image** (`mcr.microsoft.com/dotnet/sdk`), which is alone by construction. Its version would
  be typed in the workflow, beside `global.json`: the `11.0` tag moves to the next feature band, which
  `global.json` refuses, and a full version stays behind the patches `latestPatch` takes. It is also a second thing
  to pin beside the actions.
- **`actions/setup-dotnet` with one version and no directory.** It installs into `/usr/share/dotnet`, where the
  image's SDKs are.
- **`dotnet --list-sdks` as the only check.** It reads the host. That Metalama searches the same installation and
  no other was measured for this record (KB-068), not documented, and a later version may search more.
- **Taking the Pack job's artifact as the feed.** The job would wait for Pack, and Pack and Consumer were moved
  beside the test legs for the wall clock (decision 113, #117). What decides this failure is the Metalama version
  the Generators package depends on, which is the same in both feeds. The bytes
  [decision 134](0134-the-release-publishes-the-packages-ci-packed.md) publishes are Pack's, which that job
  smoke-tests; this job's are packed from the same commit.
- **Running the `net10.0` consumers on the .NET 11 runtime by roll-forward.** Measured: `host` passes, and
  `walkthrough` answers three refused bodies as ASP.NET Core 11 does (KB-062). That is no .NET 10 run, and no
  consumer deploys it.
- **A .NET 10 runtime installed into the installation.** It then holds more than decision 129 asks for, and the
  runs it would add are already the other jobs'.
- **Seeding CI with a commit that breaks the packages.** The control shows the failure on every run without one.

## Evidence

Measured 2026-11-29 with SDK 11.0.100, `release/2.4.0` at fe8e4ff with this change, packages `2.4.0-preview.1` on
Metalama 2027.0.9-preview.

macOS 27 arm64. `/usr/local/share/dotnet` holds SDK 9.0.321, 10.0.404 and 11.0.100, and `~/.dotnet-sdk11-ga` SDK
11.0.100 alone, first on `PATH` and in `DOTNET_ROOT`:

| `--sdk-alone` run | Result |
|---|---|
| the packed feed | passes, 52 assertions, 84 s: `net11.host` and `net11.web` built and run; `layered`, `host` and `walkthrough` built |
| the feed with the Generators package's `Metalama.Framework` dependency put back to 2026.1.30 | fails: the Razor component of `layered` reports no `CMTK0001`, and the build of `host` fails with `LAMA0625` for the Razor compiler |
| the same feed, from `/usr/local/share/dotnet` | refused: "holds 3" |
| `--only walkthrough` without `--sdk-alone`, `DOTNET_ROLL_FORWARD=Major` | builds, and `noAt`, `noEmail` and `zero` are not what the page states: a validation problem with the converter's message |
| `--only host`, the same way | passes, 29 assertions |
| `--only aot` without `--sdk-alone` | the web application is published and run as native code; `dotnet ef dbcontext optimize` then fails: "Run "dotnet tool restore" to make the "dotnet-ef" command available" |

Linux arm64, a container of `mcr.microsoft.com/dotnet/sdk:10.0`, which has SDK 10.0.404 in `/usr/share/dotnet`, with
SDK 11.0.100 put into `/opt/dotnet-alone` by Microsoft's install script and `PATH` and `DOTNET_ROOT` set as
`actions/setup-dotnet` sets them. No Metalama licence is in the container.

| Step | Result |
|---|---|
| the control alone | `LAMA0625`, "Installed SDKs found: 11.0.100." |
| `dotnet build tools/ConsumerSmokeTest -c Release` | builds, 4 s |
| `consumer-smoke-test.dll --sdk-alone`, packing its own feed | passes, 52 assertions, 134 s, the solution's build and pack included |
| the same without `RollForward` in the tool's project | the dll exits 150: "Framework: 'Microsoft.NETCore.App', version '10.0.0'", found 11.0.0 |

`actions/setup-dotnet` at 26b0ec1 (v5.4.0), read in its README and `src/installer.ts`: it installs into
`DOTNET_INSTALL_DIR`, whose default on Ubuntu is `/usr/share/dotnet`, adds it to `PATH` and exports `DOTNET_ROOT`.

`ReleaseWiringTests` and `GateTests`, each seed caught: the step without `--sdk-alone`, no `DOTNET_INSTALL_DIR`, one
outside `$RUNNER_TEMP`, one named after `setup-dotnet`, a typed `dotnet-version`, a second `setup-dotnet`, the job
outside the CI job's `needs`, the job under `always()`, and `Gate.Jobs` without the job.

Not measured here: a hosted runner, which the pull request's run is the first to show, with what its image lists;
Windows and macOS runners; and a `net10.0` binary built where the SDK is alone, run on .NET 10.

## Consequences

- Decision 113's pack lane has three jobs. Its index row names this record.
- A run that selects the pack lane gains a job beside the others, and no job waits for it but the gate.
- [Decision 131](0131-the-sdk-pin-moves-to-11-0-1xx.md) left "an installation with SDK 11 alone" unmeasured for the
  repository's own build. The solution builds and packs there on Linux, and the job repeats it. Its tests are not
  run there: they target `net10.0`.
- The control reads nuget.org for 2.3.1 and Metalama 2026.1.30's message. Both are fixed. When the pinned SDK's
  Razor compiler no longer needs a newer Roslyn than Metalama 2026.1 has, or 2.3.1 fails there for another reason,
  the control is replaced by a record that names what then shows the installation is alone.
- A consumer whose target has no runtime in the installation is built and reported as "built, not run", in the
  run's last line. A new consumer on `net10.0` joins that list without an edit.
- #281 closes when the job has passed on a hosted runner. The stable tag's condition is the same job on the SDK
  `global.json` then pins.
