---
verified: 2026-11-29
pins:
  - external ASP.NET-Core 11.0.0
  - external ASP.NET-Core 10.0.15
source: a host without TypeKit and with no OpenApiVersion set, and the same host under OpenApi3_2 and OpenApi3_1, its document read on net11.0 (Microsoft.AspNetCore.OpenApi 11.0.0, Microsoft.OpenApi 3.x) and on net10.0 (10.0.12); https://learn.microsoft.com/aspnet/core/release-notes/aspnetcore-11 (updated 2026-11-23), "Generated OpenAPI documents now target OpenAPI 3.2 by default. Documents continue to generate as before."
turned-on: check 1 of issue 214, the version axis of the ASP.NET Core tests (OpenApiVersions, DocumentVersionTests) and the described-schema transformer, which treats 3.2 as 3.1
test: test/CodoMetis.TypeKit.Facts/KB072.cs
---

# KB-072. ASP.NET Core 11 writes an OpenAPI 3.2 document unless the host names another version, with 3.1's schemas

A host that sets no `OpenApiOptions.OpenApiVersion` writes `"openapi": "3.1.x"` on ASP.NET Core 10 and
`"openapi": "3.2.0"` on ASP.NET Core 11. `OpenApiSpecVersion.OpenApi3_2` exists on the 11 line alone, and
`options.OpenApiVersion = OpenApiSpecVersion.OpenApi3_1` goes back.

For a body with a nullable number, an enum, a list and a dictionary, and a nullable query parameter, the `paths` and
the `components` of the 3.2 document are those of the 3.1 document, byte for byte: 3.2 is JSON Schema 2020-12 as
3.1 is, null a type among the types. What 3.2 adds is outside the schemas: `itemSchema` for a stream
([KB-071](KB-071-asp-net-core-11-describes-a-server-sent-event-by-its-item-schema.md)), and a `query` operation.

So a value object's schema under 3.2 is what it is under 3.1, and the whole of the ASP.NET Core tests' 3.1 rows pass
under 3.2 on `net11.0` (2026-11-29, 651 rows).

Not measured: the `query` operation, and a document transformer that reads the version.
