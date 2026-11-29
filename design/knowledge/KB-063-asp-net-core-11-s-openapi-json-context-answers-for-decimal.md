---
verified: 2026-11-29
pins:
  - external ASP.NET-Core 11.0.0
  - external ASP.NET-Core 10.0.15
source: the probe host of DescribedSchemaTests with DecimalStringJsonConverter in the options' converters and a resolver for decimal inserted at index 0 of the chain, on net10.0 (runtime 10.0.15) and net11.0 (runtime 11.0.0); a console program with the same two and no ASP.NET, on both runtimes, macOS arm64
turned-on: DescribedSchemaTests' writer "a resolver's decimal converter over the options'", and issue 214
test: test/CodoMetis.TypeKit.Facts/KB063.cs
---

# KB-063. In a host with `AddOpenApi()`, ASP.NET Core 11 writes a `decimal` with the options' converter where a resolver the application put first would write it

The HTTP JSON options of a host with `AddOpenApi()` have this resolver chain on both versions, with a resolver the
application inserts at index 0 in its `ConfigureHttpJsonOptions`:
`Microsoft.AspNetCore.OpenApi.OpenApiJsonSchemaContext`, the application's resolver, `DefaultJsonTypeInfoResolver`.

| | ASP.NET Core 10 | ASP.NET Core 11 |
|---|---|---|
| `options.GetTypeInfo(typeof(decimal)).Converter` | the resolver's | the options' |
| `JsonSerializer.Serialize(7.8m, options)` | `7.8` | `"7.8"` |

Without ASP.NET, the same options' converter and resolver give the resolver's answer on both runtimes
([KB-007](KB-007-a-resolver-s-contract-wins-over-the-options-converters.md) holds on .NET 11). So the difference is
the context ASP.NET puts first: on ASP.NET Core 11 it answers for `decimal`, and a source-generated context's
contract takes a converter of the options. Read from the chain and the answers, not from ASP.NET's source.

A value object over a `decimal` is written as the plain `decimal` is in both, a string on ASP.NET Core 11, and its
schema says so.

Not measured: which other types the context answers for on ASP.NET Core 11, and a host without `AddOpenApi()`.

Held per line by `KB063` since the facts run on `net11.0` too (2026-11-29); `DescribedSchemaTests` holds the schema to
what is written on both targets.
