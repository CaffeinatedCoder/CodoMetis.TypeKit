# Roadmap

What is open, and nothing else. Done work is in the [changelog](../CHANGELOG.md) and in git. Each
item names the decision that scoped it, or the review that found it. A Warning may learn and a
refusal may relax in any minor version; an Error that reports more waits for a major
([decision 34](adr/0034-errors-fixed-within-major-version-warnings.md)), unless only that minor version's
new API can write the form ([decision 118](adr/0118-an-error-may-learn-a-form-only-new-api-can-write.md)).

## 2.2.0, consolidation

2.2.0 adds no public API. The probe gate binds from this release
([decision 97](adr/0097-2-2-0-is-a-consolidation-release-and-the-gate-binds.md)). Any gap below that is a
defect, a cost or a missing guard may land here; one that adds surface waits for 2.3.0.

- The probing harness (WS2 of the agentic issue-finding concept) is done
  ([decision 108](adr/0108-a-probe-check-earns-credit-against-a-baseline-and-ws2-closes.md)).
  WS3 (beyond pairs), WS4 (the mutation nightly), the second half of WS5 (the finder benchmark at equal budgets) and
  WS6 (PostgreSQL in CI) were dropped on 2026-10-17 by the maintainer's decision, and are not scheduled.

## 2.3.0, additive

Decided, moved to 2.2 when 2.1.0 shipped without them ([decision 88](adr/0088-2-1-0-ships-without-its-open-roadmap-items.md)),
and then to 2.3 when 2.2.0 became a consolidation release ([decision 97](adr/0097-2-2-0-is-a-consolidation-release-and-the-gate-binds.md)).

Its one item, a default `ulong` key, landed ([decision 114](adr/0114-a-value-object-s-temporary-number-is-its-wrapped-type-s.md));
what else 2.3.0 ships is tracked in its epic.

## Gaps, in any 2.x

Small, each closable in a minor version. Found by the reviews named.

- A default `ulong` value-object key in a compiled model made with `--nativeaot`, which writes the type mappings out as
  code without the factory their converters' hints carry, or configured with `ValueObjectConverter` by hand, whose
  mapping has none: both still throw at `Add` where the column is a `decimal`
  ([decision 114](adr/0114-a-value-object-s-temporary-number-is-its-wrapped-type-s.md)).

**Analyzers**
- CMTK0003: `WhenAny` over held tasks; an async expression-bodied member in the IDE, where Metalama
  has not run; and decide whether a tap on a property or an indexer, and a result a cache's
  `GetOrAdd` still holds, are drops, which it reports today.
- CMTK0010's cost: `GetSymbolInfo` on every generic name, about 0.5 s on a 6.7k-line file, and since
  2.1.0 a semantic-model query per `foreach`, `await`, deconstruction, positional pattern and
  collection expression. Measure on the same file before and after.

**Generators**
- A C# keyword in a namespace fails with LAMA0041, not a CMTK error. A closed set's member declared with
  one, `@default`, is generated since 2.4.0 (#361).

**Run time**
- The Serilog policy ignores `ToMaximumStringLength`.
- Testing: an exception error prints its whole `ToString()` in a message.
- EF Core: a closed set's `.Name` in a query is not translated (it throws).
- A closed set's JSON read allocates a string per token.

## 2.x, with a spike first

- A NodaTime satellite that registers NodaTime's converters and their descriptions in one call, read
  from the patterns the host configures rather than a fixed set; NodaTime's version floors and its
  converters' trimming warnings decide whether it is a package ([decision 71](adr/0071-converters-say-what-they-write.md)).
- A stable external name for a closed-set member, apart from its C# identifier: parsing, JSON, EF,
  OpenAPI and the fault identifiers at once (proposed in the review of 2026-10-13).
- The Metalama 2027.0 upgrade, in 2.4.0 (#173), which is tagged only once 2027.0 is stable (`2027.0.5-preview` on
  2026-10-31; [decision 4](adr/0004-metalama-2026-1-x-latest-stable.md)), for both targets at once and with 2.3 on
  2026.1 ([decision 129](adr/0129-metalama-2027-0-moves-into-2-4-0.md), which moved it from 2.5.0 because on 2026.1 a
  web project fails with LAMA0625 where SDK 11 is the only SDK). It raises a floor in a minor, which
  [decision 120](adr/0120-a-net11-0-target-and-documented-floor-raises-join-a-minor.md) allows when documented: a
  project that references `Metalama.Framework` 2026.1 directly gets NU1605 and stays on TypeKit 2.3.x or raises its
  reference, and a woven `net11.0` project moves from C# 14 to 15. Its conditions: a build with no Metalama license
  passes in CI and a clean container on 2027 (#170), a CI and smoke-test lane with only SDK 11 installed builds a web
  consumer (#281, [decision 135](adr/0135-a-lane-whose-net-installation-holds-one-sdk.md)), the weaving review and the smoke test run on it, the changelog and the Generators README name the
  ceiling, the language-version change, the supported IDEs and what Metalama 2027 drops, and the release notes say
  whether 2.3.x is patched. `[Durable]` returns to the `_value` placeholder with it.
- A `net11.0` target beside `net10.0`, in a 2.x minor when a feature needs it ([decision 44](adr/0044-2-0-0-net10-0-metalama.md)),
  on the terms of [decision 120](adr/0120-a-net11-0-target-and-documented-floor-raises-join-a-minor.md): a higher
  floor in the `net11.0` group (EF Core 11 and Microsoft.AspNetCore.OpenApi 11 in the satellites) allowed when the
  changelog names it, who it reaches (an application that holds the lower version gets NU1605) and both ways out,
  and the smoke test shows it; the same generated members on every target; `LangVersion` 14 for `net10.0` and 15 for
  `net11.0` once it uses a C# 15 feature, a union a new `net11.0`-only member among them; the tests, a Native AOT
  smoke run and package validation per target. A package has the target when its code or its dependencies differ
  there, the EF Core and ASP.NET Core packages today, and every package's tests run on both
  ([decision 136](adr/0136-a-package-has-a-net11-0-asset-when-something-differs-there-and-every-package-s-tests-run-on-both-targets.md)). First the spike on an SDK 11
  compiler, no release attached (#170): `global.json` pins SDK 10.0.4xx because the Roslyn band changes what
  Metalama emits, and the SDK is generally available in November 2026.

## Blocked upstream

- Documentation for generated members, so IntelliSense shows them: it needs Metalama to copy a
  template's XML comment to the member it introduces, or to take one through the builder, measured
  absent in 2026.1.29 and 2027.0.3-preview (`spikes/IntroducedMemberDocs`). Ask upstream; then
  document every generated member and test a consumer's XML documentation file.

## 3.0.0

- CMTK0010 checks `[Abstract]`, `[Sealed]`, `[Record]` and `[Concrete]` at a method the compiler binds by
  pattern too, as it checks the kinds 2.1.0 added ([decision 89](adr/0089-cmtk0010-at-methods-bound-by-pattern.md)).
- CMTK0010 refuses `Enum`, `Delegate`, `MulticastDelegate`, `ValueType` and `Array` under `[Unsealed]`: abstract
  classes nothing can derive from, which 2.x accepts since refusing them reports more under an Error
  ([decision 34](adr/0034-errors-fixed-within-major-version-warnings.md); found by `TypeArgumentKinds`, 2026-10-15).
  So is a C# 15 `closed` class, which only its own assembly can derive from (KB-081,
  [decision 143](adr/0143-the-other-attributes-read-a-union-as-its-struct-and-a-closed-class-as-abstract.md)).
- An endpoint whose fault types write one name for two members stops the host, where 2.x logs a
  warning ([decision 90](adr/0090-faults-alike-are-a-warning-until-3-0.md)).
- CMTK1023, a base record's equality that the generated one does not call, becomes an Error
  ([decision 75](adr/0075-equality-over-base-record-generated.md)).
- The `net10.0` drop, and a change of `Option` or `Result` into C# 15 unions, timed to .NET 12 LTS (November
  2027) or to the end of .NET 10's life, whichever its consumers need ([decision 44](adr/0044-2-0-0-net10-0-metalama.md),
  kept for .NET 11 by [decision 120](adr/0120-a-net11-0-target-and-documented-floor-raises-join-a-minor.md): .NET 11
  is not a reason for a major, and a change to a member both targets have is). A union that is new on `net11.0`
  is an addition, and may join a 2.x minor. The compiler-made union types have a public
  `object? Value` and are serialized by System.Text.Json, so `Option` and `Result` take part in their
  pattern matching, in either release, only after a spike shows neither returns, on a branch of its own with no
  release attached.
