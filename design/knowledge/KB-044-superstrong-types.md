---
verified: 2026-12-21
pins:
  - external SuperStrong.Types 1.0.2
source: the SuperStrong.Types repository at commit a8f2a26, the commit the 1.0.2 nuspec names, diffed against 1ed955b, and the 1.0.2 nuspecs on api.nuget.org (2026-12-21); before that at commit 1ed955b, the commit the 1.0.1 nuspec names (1.0.1 has no tag or GitHub release), diffed against tag v1.0.0, and the 1.0.1 nupkg and package listings on api.nuget.org (2026-11-30); first read at tag v1.0.0 (commit 1d059e0) by a research agent and spot-checked (2026-10-29)
turned-on: the SuperStrong.Types column of the value-object table in docs/comparison.md
test: none, a competitor's feature, read from its source and package
---

# KB-044. SuperStrong.Types 1.0.2 is an attribute on a partial class, validated everywhere it creates a value, with no Native AOT declaration

- 1.0.2 released 2026-12-20: one commit, which adds `SuperStrong.Types.EntityFrameworkCore.V11` (`net11.0`, EF Core
  `[11.0.0,12.0.0)`) beside `.V10`. Both compile the same source files, moved and not changed, so what is said of EF
  Core below holds for each. No other source file changed, and the other packages are 1.0.2 with the ranges below.
- 1.0.1 released 2026-11-22; 1.0.0 on 2026-07-21 (1.0.0-alpha.1 on 2026-06-14). Packages: `SuperStrong.Types` (the
  generator, analyzers and code fixes ship inside it), `.EntityFrameworkCore.V10`, `.AspNetCore.OpenApi.V10`,
  `.HotChocolate.V16` and `.NewtonsoftJson.V13`, all 1.0.1. In 1.0.1 the integration packages were renamed for the
  major version of the library they integrate; the old names stay at 1.0.0. No C# source changed between v1.0.0 and
  1.0.1 except tests: the rename, build properties, analyzer release files and docs.
- Each integration package accepts one major version of its library, as 1.0.0 did: EF Core and
  Microsoft.AspNetCore.OpenApi `[10.0.0,11.0.0)`, Hot Chocolate `[16.0.0,17.0.0)`, Newtonsoft.Json `[13.0.2,14.0.0)`.
  Since 1.0.2 EF Core 11 has its own package; none supports Microsoft.AspNetCore.OpenApi 11.
- Declared by `[StrongType<TPrimitive>]` (or `[StrongType<TPrimitive, TTemplate>]` for a shared definition) on a
  `partial class`. The attribute targets classes only, and a record, a base type other than `object` or an abstract
  class fails the build (SST003, SST004, SST006).
- Validation is a `Define()` method returning a definition built from validators (`IsPositive()`, `HasMaxLength()`,
  `MatchesRegex()` and others). `From` throws `StrongTypeValidationException`, `TryFrom` returns `false`. Parsing, the
  System.Text.Json and Newtonsoft.Json converters, the type converter, the EF Core value converter (reads included) and
  Hot Chocolate's input coercion all go through `From` or `TryFrom`.
- EF Core: `UseStrongTypes()` adds a type-mapping plugin for every strong type, nothing per type. A query interceptor
  translates `AsPrimitive()` (filter, projection, ordering, aggregates).
- OpenAPI: Microsoft.AspNetCore.OpenApi only, opt-in, `AddStrongTypes(representation)`: the underlying type's schema
  inline, or a named component with the underlying type's `type` and `format`. Both come from
  `GetOrCreateSchemaAsync` for the underlying type, and no code of its own describes a converter the host
  registers (read from its code; not run against such a converter).
- System.Text.Json is built in (a generated `[JsonConverter]` that writes the underlying value under the host's
  options); Newtonsoft.Json is opt-in, registered on the settings.
- One analyzer: SST005 (Warning), `Equals(T)` and `GetHashCode()` declared together. None reports `default` or `new()`.
- No `IsAotCompatible` or `IsTrimmable` in any project file, and no Native AOT step in CI. No `Option`, `Result` or smart
  enum. Targets `net10.0`; a Roslyn incremental source generator; license MIT.
