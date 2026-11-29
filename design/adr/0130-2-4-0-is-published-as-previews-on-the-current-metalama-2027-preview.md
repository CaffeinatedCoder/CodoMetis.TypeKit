# 0130. 2.4.0 is published as `2.4.0-preview.N` on the current Metalama 2027 preview, until Metalama 2027.0 is stable

Date: 2026-11-28
Status: accepted

Context: 2026-11-28, issue #284; amends [decision 129](0129-metalama-2027-0-moves-into-2-4-0.md), which tags 2.4.0
only on a stable Metalama 2027.0 and refused "a 2.4.0 on 2027.0-preview" because a stable package does not depend
on a prerelease. .NET 11 has been generally available since 2026-11-10 and Metalama 2027.0 is still a preview
(`2027.0.9-preview` on 2026-11-28, the stable planned for 2027-01-01). Until it ships, nothing on `release/2.4.0`
reaches a consumer, and two shipped packages fail on the 11 line (#285, #286). The maintainer decided on
2026-11-11 that 2.4.0 is published as previews meanwhile (#284), and on 2026-11-28, in these words: "Base all 2.4.0
versions and their previews on current Metalama 2027, keep 2.4.0 preview until Metalama releases GA".

## Decision

**Every 2.4.0 version is built on the current Metalama 2027 preview, and is itself a preview until Metalama 2027.0
is stable.** `Directory.Packages.props` names the newest `2027.0.N-preview` the suite and the smoke test ran on, and
`Version` is `2.4.0-preview.N`. A prerelease package may depend on a prerelease: NU5104 is about stable packages
only, and it is what fails the pack if `Version` is set to `2.4.0` too early (measured below).

**Decision 129's rule for the stable tag is unchanged.** `v2.4.0` is tagged only on a stable Metalama 2027.0, and
its five conditions hold for that tag.

**A new Metalama preview is taken by a change of its own.** It moves the pin, runs the suite and the smoke test on
it, and names what the new compiler asked for. A TypeKit preview is published on a Metalama preview only after
that.

**One changelog section per published version.** `CHANGELOG.md` has a `## 2.4.0-preview.N` section for each
preview, which is its release notes as for any version. The `## 2.4.0` section, written when the stable is
prepared, holds everything since 2.3.1, so a consumer of stable versions reads one section.

**What a preview promises is written where it is installed from.** The Generators README and each preview's
release notes say that it depends on a Metalama preview and is not for production, and that 2.3.x is the stable
line until `v2.4.0`.

**Conditions before `2.4.0-preview.1` is published** (issue #284, unchanged): a build with no Metalama licence
passes in CI on the Metalama preview; the lane with only SDK 11 installed builds a web consumer (#281); each
target is run, not assumed (#208); the release workflow has a prerelease path that publishes what CI packed
(#247). If a Metalama preview needs a licence or stops working at a date, the record of that preview says so and
the README names it, or no preview is published.

## Evidence

Measured 2026-11-28 on macOS arm64, SDK 10.0.404, `release/2.4.0` at 020e48c:

- With `Metalama.Framework` 2027.0.9-preview (compiler 2027.0.6-preview) the solution builds after one kind of
  change: LAMA0891, a static member of a compile-time type that is not immutable, on two lookup tables of the
  aspects, which became `ImmutableArray`. The `[Durable]` attribute #173 expected on the value placeholder is not
  asked for: the build passes under warnings as errors without it.
- The suite: 36119 passed of 37480, 1252 skipped. All 109 failures were the pack of the Generators package under
  `Version` 2.4.0: "NU5104: A stable release of a package should not have a prerelease dependency".
- With `Version` 2.4.0-preview.1 and the changelog section renamed to it, the conventions pass (2089), the pack
  and package validation against 2.3.1 included.

Not measured here: a build with no Metalama licence (this machine holds one; CI has none), the IDEs, and the
consumer matrix of decision 120.

## Consequences

- #173 is done on the preview and stays open for the stable: its conditions are the tag's.
- The first publish is `2.4.0-preview.1`, which is also the first with two targets (#208).
- [The roadmap](../roadmap.md)'s Metalama item names this record beside decision 129.
