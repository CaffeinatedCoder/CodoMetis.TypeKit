# 0150. A test leg runs as one job per shard, and the gate holds the matrix

Date: 2026-12-02
Status: accepted

Context: 2026-12-02, issue #253, amending the lanes of [decision 113](0113-ci-runs-the-lanes-a-change-can-affect.md)
and the reached suite of [decision 127](0127-a-change-to-tools-or-tests-runs-the-test-projects-it-reaches.md). Under
113 a test leg is one job: it builds the solution and runs every test project on one runner. Since
[decision 136](0136-a-package-has-a-net11-0-asset-when-something-differs-there-and-every-package-s-tests-run-on-both-targets.md)
nine test projects run on two targets, and a full run of the build workflow takes 14 to 28 minutes, set by the Linux
or the Windows test leg. The leg is bound by the runner's four cores (#251): in run 46692910994 its Test step took
1039 s for 3364 s of project time, so making tests parallel inside a project moves nothing, and the only thing left
that keeps every test is more runners.

## Decision

**A leg is one job per shard.** A shard is a solution filter under `test/shards/`, named after its file, and its job
restores, builds and tests that filter alone on a runner of its own. Four shards, split by the measured times below:

| Shard | Projects |
|---|---|
| `analyzers` | `CodoMetis.TypeKit.Analyzers.Tests` |
| `aspnetcore` | `CodoMetis.TypeKit.AspNetCore.Tests`, `CodoMetis.TypeKit.AspNetCore.Validation.Tests` |
| `efcore` | `CodoMetis.TypeKit.EntityFrameworkCore.Tests` |
| `rest` | every other project of the solution outside `src/`: the generator tests, the conventions, the samples, the tools and their tests, the benchmarks |

Every leg has the same shards, macOS included: a leg's jobs are named `Test (<runner>, <shard>)`. The Windows and
macOS jobs leave out the tests that need Docker as before, which makes `efcore` a short job there.

**A shard is a filter of projects, not of targets.** A project's two targets run in one job, side by side. A shard
that selected a target would need a second key beside the filter, a build that skips a target and a conventions
test over pairs, and the times do not ask for it: with EF Core and ASP.NET Core each alone in a shard, no shard
carries more than about a third of the suite. The analyzer tests have one target and are the largest project, so a
split by target could not shorten the longest shard either. If a measured run shows a shard past seven minutes of
tests, the next cut is a new record: for `efcore` one job per target, since its two targets wait on their own
database containers and share the runner, and for `analyzers` a cut inside the project.

**Every solution project outside `src/` is in exactly one shard.** A test project in none would be built and run by
no job, with every job green. `TestShardTests` (conventions) holds it from the solution and the filters: no project
missing, none twice, none the solution does not hold, a name of lower-case letters, digits and hyphens, and the
conventions' shard holding every project of `test/Prose.slnf`, which they read beside them. A shipping project is in
no shard; the test projects that reference it build it. The tools and the benchmarks are in `rest`, so every leg
still compiles them.

**Shards that cannot be used cost time, never tests.** `ci-lanes` makes the same check before it writes the matrix.
Where a filter cannot be read, or the filters do not hold every project once, each leg runs the whole solution as
one job, shard `all`, as under 113, and the selection's summary says why. `TestShardTests` holds the other side: the
matrix `ci-lanes` writes for the checkout is one job per leg and shard, so the fallback cannot become the normal
case unseen.

**The selection answers `matrix`**, a JSON array of the test jobs, beside `legs`, `pack`, `suite` and `projects`.
Each row names its runner (`os`), its `shard`, the `solution` it restores, builds and tests, and its `projects`. The
test job's matrix is that array alone (`include`), with no condition of its own.

- The whole suite: one row per leg and shard, the solution `test/shards/<shard>.slnf`.
- The prose suite: one row, shard `prose`, the solution `test/Prose.slnf`.
- A reached suite: each reached project runs in its shard's job. A row per leg and shard that holds a reached
  project, the solution `test/Reach.slnf`, written by the job from the row's `projects`. A change that reaches
  projects of one shard, as a tool, its tests and the conventions do, stays one job a leg; one that reaches the
  analyzer or EF Core tests runs them beside the conventions' job, not in it.

**The gate holds the matrix.** A matrix job reports one result for all its rows, so a shard that failed, was
cancelled or was skipped ends `test` that way and fails `CI` as a leg did. A row the matrix leaves out is different:
it never ran, and every job passed. So `ci-lanes gate` writes the matrix again from the checkout for the `legs`,
`suite` and `projects` the changes job answered, and fails a `matrix` that is not exactly that: a shard missing on
one leg, a row that tests another solution, one job a leg where the shards are usable, a reached project in no
row. `ReleaseWiringTests` holds the workflow to it: the test job's matrix is the selection's, with `fail-fast: false`
and no `if`.

**The release runs every shard** because it calls the build workflow, and a run that is not selected gets every
shard on every leg. Nothing in `release.yml` names a shard.

**The required check stays `CI`.** The test jobs' names change, and no ruleset names them.

## Consequences

- A full run has four test jobs a leg: four on a package change, eight with Windows, twelve on the release's pull
  request, the nightly and the release. Each repeats the checkout, the restore and the build of what its filter
  reaches, which the shipping projects are part of every time. The repository is public, so the minutes cost
  nothing, and the target is wall clock.
- The run's wall clock is no longer set by a test leg alone. Pack took 9 to 11.5 minutes in the measured runs and
  is not changed here, so it is the next thing a run waits for.
- A new project of the solution outside `src/` fails `TestShardTests` until it is in a shard. Until then its leg
  runs as one job.
- A shard's composition is a file under `test/`, so a change to one runs the whole suite (decision 127) on Linux
  and Windows, and the times move without a record. The number of shards and what they are split by are changed
  here, by a new record.
- A reached suite that crosses shards builds the shipping projects once per job instead of once.
- The conventions no longer run beside a build of the whole solution on a full run. They read sources, the index,
  MSBuild's evaluation and the restore of the shipping projects their own build orders, as in a reached suite since
  127, and the woven probes, which are in their shard.

## Evidence

Run 46692910994 (2026-12-01, a full run on `release/2.4.0`), from the Test step's own lines. Linux: 1037 s wall.
Windows: 677 s wall.

| Project | Linux | Windows |
|---|---|---|
| Analyzers.Tests | 765 s | 525 s |
| EntityFrameworkCore.Tests, net10.0 and net11.0 | 511 s and 454 s | 195 s and 200 s |
| AspNetCore.Tests, net10.0 and net11.0, with Validation.Tests | 281 s and 390 s, 6 s | 185 s and 213 s, 9 s |
| Generators.Tests, net10.0 and net11.0 | 222 s and 224 s | 123 s and 121 s |
| Conventions.Tests | 169 s | 369 s |
| the others | 342 s | 478 s |

By shard, as project time under the contention of the one job: `analyzers` 765 s and 525 s, `efcore` 965 s and
395 s, `aspnetcore` 677 s and 407 s, `rest` 957 s and 1091 s. The step ran about 3.2 projects' worth of time per
second of wall on Linux and 3.5 on Windows, so a shard with a runner to itself is expected at four to five and a
half minutes of tests. That is an expectation; the job times of three runs before and after are recorded on #253.

Measured locally on 2026-12-02 (16 cores, one project at a time), to see whether a project alone uses the cores it
gets: the analyzer tests took 137 s of wall for 529 s of CPU, and the ASP.NET Core tests on `net11.0` 32 s for
100 s. Both run three to four tests' worth of work at once, so a runner's four cores are used by one project as
they were by four. The EF Core tests on `net11.0` took 141 s of wall for 157 s of CPU in the test process: they wait
on their PostgreSQL and SQL Server containers, whose CPU is not in that figure, so the two targets of `efcore` are
two such processes and their containers on one runner, where they were four projects and the containers before.

Each new `SelectionTests` and `GateTests` row failed against the selection of 127 first. `TestShardTests` failed
with a project taken out of `test/shards/rest.slnf`, with one named in two filters, and with `ci-lanes` made to
refuse the filters; `ReleaseWiringTests` failed with a condition on the test job, with the matrix read from `legs`,
with the results' artifact named without its shard, and with the changes job's `matrix` output removed.
