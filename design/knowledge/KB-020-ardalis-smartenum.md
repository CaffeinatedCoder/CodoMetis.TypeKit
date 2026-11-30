---
verified: 2026-11-30
pins:
  - external Ardalis.SmartEnum 9.0.0
  - external Ardalis.SmartEnum.SystemTextJson 9.0.0
source: the SmartEnum repository at tag SmartEnum-v9.0 (commit 3a33e77, the commit the 9.0.0 nuspecs name), its GitHub release notes for SmartEnum-v9.0, and the nuspecs and lib folders of Ardalis.SmartEnum, .SystemTextJson and .EFCore 9.0.0 from api.nuget.org (2026-11-30); first read at tag 8.2.0 by a research agent (2026-10-13)
turned-on: the closed-set table and the smart-enum row of "Choose something else when" in docs/comparison.md, and decision 51 (a closed set parses ignoring case only on request)
test: none, a competitor's feature, read from its source and package
---

# KB-020. Ardalis.SmartEnum 9.0.0 is a run-time base class, finds its members by reflection, and requires no member in `When`

- A smart enum derives from `SmartEnum<TEnum, TValue>`; each member is `new(string name, TValue value)`. Members
  are found by reflection at run time: no generator, no analyzers, no OpenAPI.
- `When(...).Then(...)` does not require every member.
- `FromName(name, ignoreCase = false)` and `TryFromName` are ordinal unless asked. The ignore-case lookup builds a
  dictionary with `ToDictionary`, so two names differing only in case throw on the first such call.
- JSON in separate packages (`Ardalis.SmartEnum.SystemTextJson` 9.0.0, `.JsonNet`, `.Utf8Json`, `.MessagePack`),
  a converter attribute per type, writing the name or the value.
- EF Core in `Ardalis.SmartEnum.EFCore`, by convention (`ConfigureSmartEnum()`, in the `Ardalis.SmartEnum.EFCore`
  namespace since 9.0.0) or per model; the column is the value.
- The name is a free string, so the wire name can differ from the C# identifier.
- 9.0.0 released 2026-11-24, all eleven packages together; 8.2.0 was 2024-11-19. Targets `netstandard2.0`, `net10.0`
  and `net11.0` (9.0.0 dropped `net6.0` to `net8.0`). Between 8.2 and 9.0 the lookups and `When` changed only in
  null-check style and one doc comment.
- License MIT. The release notes call 9.0.0 the last MIT-licensed release: later releases require a commercial
  license, possibly free.
