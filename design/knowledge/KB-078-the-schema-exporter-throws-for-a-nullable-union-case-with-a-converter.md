---
verified: 2026-12-01
pins:
  - sdk 11.0.1xx
  - external System.Text.Json 11.0.0
  - external ASP.NET-Core 11.0.0
source: measured on the .NET 11.0.0 runtime with JsonSerializerOptions.GetJsonSchemaAsNode over C# 15 unions under DefaultJsonTypeInfoResolver, and with an ASP.NET Core 11 minimal API host returning union(ProbeId?, string) with and without AddTypeKit; the stack trace ends in JsonSchemaExporter.MapJsonSchemaCore, JsonSchema.VerifyMutable
turned-on: issue 321 (each case of a union described in the OpenAPI document), found while widening its test over a nullable case
test: test/CodoMetis.TypeKit.Facts/KB078.cs
---

# KB-078. System.Text.Json's schema exporter throws for a union with a nullable case whose struct has a converter of its own

`JsonSchemaExporter` describes a C# 15 union as an `anyOf` of one schema per case. For a case that is a nullable
struct with a converter of its own, `union MaybeText(Text?, string)` where `Text` carries `[JsonConverter]`, it throws
`InvalidOperationException`, "Operation is not valid due to the current state of the object.", from
`JsonSchema.VerifyMutable`. The exporter describes a converter's type as the shared schema `true` (the second row), and a
nullable case would have to change that schema to admit `null`; that is the likely cause, read from the stack and not
from the source.

| Union | Exported |
|---|---|
| `union(Text?, string)` | throws |
| `union(Text, string)` | `{"anyOf":[true,{"type":["string","null"]}]}` |
| `union(Plain?, string)`, a struct without a converter | `{"anyOf":[{"type":["object","null"],…},{"type":["string","null"]}]}` |
| `Text?` alone | `true` |

ASP.NET Core 11 builds an OpenAPI document through the exporter, so `GET /openapi/v1.json` fails with the same exception
for any endpoint that returns or takes such a union, before any schema transformer runs: with TypeKit's or without.

So for TypeKit: a union with a nullable value-object case, `union(OrderId?, string)`, cannot be described on ASP.NET Core
11.0.0, and nothing in a transformer can change that. The value object itself is not the cause; any struct with a
converter is.

Not measured: whether a later 11.0.x patch fixes it, and a nullable case under a source-generated context.
