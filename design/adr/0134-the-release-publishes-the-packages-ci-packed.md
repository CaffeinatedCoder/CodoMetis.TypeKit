# 0134. The release publishes the packages CI packed, checks the tag before CI, and holds a preview to the same checks

Date: 2026-11-29
Status: accepted

Context: 2026-11-29, issue #247, with the prerelease path that issue #284 and
[decision 130](0130-2-4-0-is-published-as-previews-on-the-current-metalama-2027-preview.md) name as a condition
of the first `2.4.0-preview.N`; amends the release part of
[decision 113](0113-ci-runs-the-lanes-a-change-can-affect.md) ("The release runs every lane before it verifies").
Under decision 113 `release.yml` called `dotnet.yml` with every lane and then, in `verify`, built, tested, packed,
smoke-tested and wrote the SBOMs a second time. The call's own Pack job had already packed that commit,
smoke-tested the packed feed and written the SBOMs. A tag waited 39 minutes for the approval at v2.3.0 and 30 at
v2.3.1, and the tag and changelog checks, which take seconds, ran only after CI's 14 to 18 minutes. The job split
and the proposal are the issue's. What a preview's changelog heading, analyzer rules and package validation
baseline are at its tag was decided while doing it, from the measurements below.

## Decision

**Five jobs, one build.** `preflight`, `ci`, `verify`, `publish`, `release`. Nothing in `release.yml` builds,
tests or packs the solution: the only `dotnet` commands it runs evaluate the version, build and run its check,
and push.

**A preflight ahead of CI.** `preflight` evaluates `Version` with MSBuild and runs `release-check preflight`:
the version is `<major>.<minor>.<patch>` with an optional `-<prerelease>`; a tag is `v<version>`, exactly; the
changelog has the version's own section; and for a tag, or for a run that publishes, its heading carries a date.
`ci` needs `preflight`, so a mistyped tag or an undated section fails before a lane starts. A dispatch with the
dry run off publishes without a tag, so it is held to the dated heading as a tag is; before, only a tag was. A dry
run from a branch may still read `Unreleased`.

**The packages published are the ones CI's Pack job packed.** `dotnet.yml`'s Pack job builds, packs, runs the
smoke test against that feed, writes one SBOM per package and uploads all of it as the run's `nupkg` artifact; no
step of it carries a condition. `verify`, `publish` and `release` each download that artifact by that name. The
packages nuget.org receives are then the files the smoke test installed, not a second pack of the same commit.

**`verify` holds the artifact to the release** with `release-check packages`, before anyone is asked to
approve: every shipping project (`src/<Id>/<Id>.csproj`) has its `<Id>.<version>.nupkg`, whose nuspec names that
id, that version and the commit the run is for; a package with an assembly has its symbol package; every package
has its SBOM; nothing else is in the artifact; and every target of a package has the package's assembly and a
dependency group of its own. The job summary lists each package with its targets, which is what the approver
reads.

**The run whose packages are published restores no cache** (#249). `ci` passes `publishing: true`, a
`workflow_call` input of `dotnet.yml`, and every cache step there carries `if: ${{ !inputs.publishing }}`.
`dotnet.yml` has no cache step yet; the input and the test that holds the condition are in place for the first
one. `release.yml` itself caches nothing.

**The checks are a tool project**, `tools/ReleaseCheck`, under
[decision 92](0092-repository-tooling-is-dotnet-and-ci-needs-no-ai.md): they read text and packages, they decide
what is published, and as shell in a workflow they could only be tried by tagging. Each rule has a case in the
tool's tests, and the workflow's wiring is held by `ReleaseWiringTests`.

**The permission split stands.** Only `publish` holds `id-token: write`, only `release` holds `contents: write`,
and `preflight`, `ci` and `verify` hold `contents: read` alone.

**A preview is tagged and checked as any version.** A prerelease version, `2.4.0-preview.1`:

- **Its changelog heading is dated at the tag**, `## 2.4.0-preview.1 — 2026-12-01`, and its links name its tag.
  The section is the GitHub release's notes and every package's, frozen with the version, as for a stable version
  (decision 130).
- **Its GitHub release is a prerelease and is not Latest.** The `release` job passes `--prerelease --latest=false`
  when the preflight reports a prerelease, and neither otherwise. Both flags, so neither rests on what GitHub does
  with the other. 2.3.x stays the release the repository's page offers until `v2.4.0`.
- **It ships no analyzer rule as contract.** Release tracking refuses a header that is no `System.Version`
  ([KB-067](../knowledge/KB-067-analyzer-release-tracking-takes-no-prerelease-version.md)), so
  `AnalyzerReleases.Shipped.md` gets no `## Release 2.4.0-preview.1`. A preview's rules stay unshipped and may
  still change; the stable version ships them.
- **It is never the package validation baseline.** The baseline stays the last stable release, 2.3.1 through
  every `2.4.0-preview.N` and for 2.4.0 itself. A stable version promises the surface of the stable version before
  it, and a preview may change what an earlier preview added.

**Package validation runs at pack, for each target, and nowhere else.** The release compares no surface itself:
the pack of the Pack job does, against the baseline for each target the baseline has, and inside a package each
target against the one below it (measured below). `PackageValidationTests` holds what that rests on, from
MSBuild's evaluation of each shipping project: validation is on, and the baseline is `Directory.Build.props`'s. A
package the baseline version did not have yet clears the property under a condition that names that version, so
the exception ends when the baseline moves. A target whose assembly or dependency group the pack leaves out is the
pack's own to refuse (NU5128, an error here); `verify` reads the same from the artifact.

Refused:

- **Running the suite again in `verify`.** The three test legs of the same run, on the same commit, ran it.
- **A second artifact, `nupkg-<version>`, uploaded by `verify`.** `publish` would then push a copy; an artifact
  cannot be uploaded twice under one name in a run, so the one `verify` read is the one `publish` reads.
- **Running package validation again on the downloaded packages.** ApiCompat needs each target's references,
  which means restoring and building the projects: the second build this record removes.
- **A preview's heading left `Unreleased`.** Its notes on nuget.org and GitHub would be those of a version the
  changelog says was never released.

## Evidence

Read from the runs of the two releases before this record (`gh run view`):

| Tag | CI, every lane | `verify`, the second build | Tag to approval |
|---|---|---|---|
| v2.3.0 (40956460744) | 18 min 26 s | 20 min 34 s | 39 min 02 s |
| v2.3.1 (41204073726) | 14 min 02 s | 16 min 17 s | 30 min 21 s |

Measured 2026-11-29 on macOS arm64, SDK 11.0.100, `release/2.4.0` at 4a68930:

- **The check on real packages.** The solution built in Release, packed with `--no-build` and the SBOMs written
  as the Pack job writes them: `release-check packages` passes on the seven packages, and reads `net10.0, net11.0`
  for the EF Core and ASP.NET Core packages and `net10.0` for the others, the analyzer package having no `lib/`.
- **Package validation compares the targets of one package.** With `ClosedSetConverter<TSet>.ProviderValue`
  made internal on `net11.0` alone, `dotnet pack` of the EF Core package fails with CP0002, "exists on
  lib/net10.0/CodoMetis.TypeKit.EntityFrameworkCore.dll but not on lib/net11.0/...", with and without
  `--no-build`. The failed pack still writes the `.nupkg`, so it is the job's failure that keeps it out of the
  artifact.
- **A target packed without its assembly fails the pack.** With `IncludeBuildOutput` false for `net11.0` alone,
  the pack of the EF Core package fails with NU5128 and writes no package.
- **A prerelease header fails the analyzer's build.** `## Release 2.4.0-preview.1` in
  `AnalyzerReleases.Shipped.md`: RS2007, "missing or invalid release header" (KB-067).
- **Each rule fails without its guard.** 40 defects seeded into the two workflows are each caught by the
  `ReleaseWiringTests` case that names the rule. Each of the tool's 22 rules, deleted or weakened, fails its cases
  in `PreflightTests` or `PackagesTests`. Six seeds in the project files (validation off, the baseline dropped,
  conditioned on another version, left at 2.3.0 or set to a preview) fail `PackageValidationTests`.
- **A preview's commits pass, and failed before.** With the section dated `2026-12-01` and its links at
  `blob/v2.4.0-preview.1/`, `ChangelogTests` passes; with the next preview opened above it and `Version` raised,
  it passes with the baseline at 2.3.1. As the tests stood, the first asked for `## Release 2.4.0-preview.1`,
  which cannot build, and the second for a baseline of `2.4.0-preview.1`.

The dry run, `workflow_dispatch` with `dry_run: true` on the branch at fcf21cf (run 46264459029, 2026-11-29):

| Job | Time |
|---|---|
| `preflight` | 20 s: 7 s to evaluate `Version`, 7 s to build the check, 1 s to run it |
| `ci`, every lane | 18 min 14 s: Linux 17 min 30 s, Windows 17 min 15 s, macOS 13 min 43 s, Pack 7 min 27 s, Consumer 6 min 56 s |
| `verify` | 17 s, 10 of them the build of the check |
| Dispatch to the end of `verify`, where the approval is asked for | 18 min 57 s |

- `ci` started when `preflight` had passed. `verify` downloaded the `nupkg` artifact the call's Pack job had
  uploaded, and the check passed on it: seven packages at 2.4.0-preview.1, packed from fcf21cf, `net10.0, net11.0`
  for the EF Core and ASP.NET Core packages. So a caller's job reads a called workflow's artifact, and the
  boolean input is taken.
- The run has one package artifact, `nupkg`, beside the three legs' test results. The solution was built once, in
  Pack; `verify` ran `dotnet build tools/ReleaseCheck` and the check, and nothing else.
- No step of any job uses a cache action, and the Pack job's log shows none restored. `dotnet.yml` has no cache
  step yet, so this is true by absence until #249 adds one.
- `publish` and `release` were skipped, as in every dry run.

Not shown by a dry run, and read only: that `gh release create` takes `--prerelease` with `--latest=false` (gh
2.106.0's flags and source), and that an artifact's name is taken once per run (GitHub's documentation). A tag's
refusal was run locally and not on GitHub: the preflight answers exit 1 for `refs/tags/v2.4.0` against
2.4.0-preview.1, in the step that took 1 s above.

## Consequences

- A tag reaches the approval after the preflight, CI and a check of its artifact: 19 minutes in the dry run, under
  one of them outside CI, where v2.3.1 took 30 and v2.3.0 took 39. CI itself is slower than it was then,
  since the tests now run on two targets. The first tag is measured in #247.
- A release has one pack, in a job that also runs on pull requests. A change to the Pack job is now a change to
  what is published, and `ReleaseWiringTests` reads it as one.
- The Pack job's steps carry no condition, but the job runs only when the pack lane is selected. Every run that
  is not selected by a diff selects it (decision 113), the release's call among them, and a release whose Pack
  job did not run has no artifact and fails in `verify`.
- A re-run of `publish` pushes the same artifact again, which `--skip-duplicate` makes safe, as before.
- Decision 113's index row names this record. Its other parts stand: the lanes, the gate, the concurrency group
  under the call and the nightly run.
- CONTRIBUTING's "Releasing" says what a preview's steps are.
