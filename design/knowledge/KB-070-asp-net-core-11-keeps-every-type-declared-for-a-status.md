---
verified: 2026-11-29
pins:
  - external ASP.NET-Core 11.0.0
  - external ASP.NET-Core 10.0.15
source: a host without TypeKit, MapGet(...).Produces<ProblemDetails>(404).Produces<Order>(404), the same with Produces<string>(404, "text/plain") second, and an MVC action with [ProducesResponseType<ProblemDetails>(404)] and [ProducesResponseType<Order>(404)], its document read on net10.0 (Microsoft.AspNetCore.OpenApi 10.0.12) and on net11.0 (11.0.0), macOS arm64; https://learn.microsoft.com/aspnet/core/release-notes/aspnetcore-11 (updated 2026-11-23), "Minimal API endpoints can support multiple Produces extension method calls for the same status code", and its include-metadata page, "Earlier releases kept only the last declaration for each status code"
turned-on: issue 299, where the fault-response transformer put fault and rule on the anyOf of a problem and another type, and check 3 of issue 214 (FaultResponseTests' several types at one status)
test: test/CodoMetis.TypeKit.Facts/KB070.cs
---

# KB-070. ASP.NET Core 11 keeps every type an endpoint declares for a status, and writes several under one media type as an `anyOf`

| Declared for 404 | ASP.NET Core 10 | ASP.NET Core 11 |
|---|---|---|
| `Produces<ProblemDetails>(404).Produces<Order>(404)` | `application/json`: `Order` | `application/json`: `{"anyOf":[{"$ref":"…/Order"},{"$ref":"…/ProblemDetails"}]}` |
| `Produces<ProblemDetails>(404).Produces<string>(404, "text/plain")` | `text/plain`: a string | `application/json`: `ProblemDetails`, and `text/plain`: a string |
| `ProducesProblem(404).Produces<Order>(404)` | `application/json`: `Order` | `application/json`: `Order`, and `application/problem+json`: `ProblemDetails` |

ASP.NET Core 10 writes the last declaration. ASP.NET Core 11 writes every one: a media type each where they differ,
and one `anyOf` of the types where they share one, the same whichever is declared first. Two
`[ProducesResponseType]` attributes on an MVC action give the same, and there a type and a string declared without a
media type share every media type, so they are an `anyOf` too. In an OpenAPI 2.0 document the `anyOf` is written as
an `allOf` of its first type.

The `anyOf` is an inline schema of the response, not a component, and its alternatives are the references ASP.NET
writes for the types elsewhere, or their inline schemas where the host inlines them.

Not measured: more than two types, `Results<…>` return types that share a status, and the order of the alternatives
beyond these pairs.
