# 0131. `global.json` pins the .NET 11 SDK, band 11.0.1xx

Date: 2026-11-28
Status: accepted

Context: 2026-11-28, issues #170 and #208. [Decision 120](0120-a-net11-0-target-and-documented-floor-raises-join-a-minor.md)
says the SDK comes first: a `net11.0` target needs SDK 11, which changes the compiler under the `net10.0` assets
too, so "the pin moves by a record of its own, after the SDK is generally available". SDK 11.0.100 has been
generally available since 2026-11-10. `global.json` pinned 10.0.402 with `latestPatch`, because a different Roslyn
band can change what Metalama and the analyzers emit.

## Decision

**`global.json` pins SDK 11.0.100 with `rollForward: latestPatch` and no prereleases**, as it pinned 10.0.402:
patches inside the 11.0.1xx band are taken, another band is not.

**It moves after the Generators package is on Metalama 2027**, never before. On Metalama 2026.1.30 the repository
does not build on SDK 11.0.100 (below). In a project woven by Metalama the SDK does not choose the compiler,
Metalama's does, so the pin is this repository's own build and the packages Metalama does not touch.

**Every fact pinned to the SDK band is run again on the new band.** `docs-query check` reports each
`sdk 10.0.4xx` pin as `fact-behind`. A fact with a test in `test/CodoMetis.TypeKit.Facts` is verified by that test
passing on the new band, and its pin and date then move. The facts measure the `net10.0` run, as before; a
`net11.0` run of the facts project is #208's.

## Evidence

Measured 2026-11-28 on macOS arm64, with SDK 10.0.404 and 9.0.321 in the same installation:

| `release/2.4.0` at 020e48c | SDK 10.0.404 | SDK 11.0.100 |
|---|---|---|
| Metalama 2026.1.30 | builds (CI, 2026-10-31) | fails: CS8034 in `CodoMetis.TypeKit.Generators`, Metalama's compiler 2026.1.20 cannot load the `Microsoft.CodeAnalysis.NetAnalyzers` 10.0.401 it substitutes for the SDK's ("incorrect format", "The data is invalid"), an error under warnings as errors |
| Metalama 2027.0.9-preview | builds; 36119 passed, 109 failed on NU5104 alone ([decision 130](0130-2-4-0-is-published-as-previews-on-the-current-metalama-2027-preview.md)) | builds from scratch with no warning; 36227 passed of 37480, 1252 skipped, 1 failed: `docs-query check`, on the 19 facts pinned to `sdk 10.0.4xx` |

The CS8034 is not in every woven project: a single console project with the 2.3.1 packages on Metalama 2026.1.30
builds on SDK 11.0.100 without it, while the repository's Generators project and a two-project consumer show it.
What decides it was not found, and with Metalama 2027 it does not occur.

The 19 facts' tests are in the 36227: they passed on SDK 11.0.100, so their pins move to `sdk 11.0.1xx` with this
date.

Not measured: Linux and Windows on SDK 11 (CI does, on the pull request), the packed `net10.0` assets compared
byte for byte with those of SDK 10 (#170), and an installation with SDK 11 alone (#281).

## Consequences

- CI takes the SDK from `global.json`, so every job that reads it moves with this change. The release workflow's
  publish job installs `10.0.x` only to push packages, and is left as it is.
- A contributor needs SDK 11.0.1xx. `CONTRIBUTING.md` already says "the SDK that `global.json` names".
- #170's first measurement is this record; its other rows stay open.
