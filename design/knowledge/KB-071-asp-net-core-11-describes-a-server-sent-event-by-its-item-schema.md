---
verified: 2026-11-29
pins:
  - external ASP.NET-Core 11.0.0
  - external ASP.NET-Core 10.0.15
source: a host without TypeKit, MapGet(..., () => TypedResults.ServerSentEvents(IAsyncEnumerable<SseItem<T>>)) for T a record, a Guid and an int, its document read under OpenApi3_2, OpenApi3_1 and OpenApi3_0 on net11.0 (Microsoft.AspNetCore.OpenApi 11.0.0) and under 3.1 and 3.0 on net10.0 (10.0.12), macOS arm64; https://learn.microsoft.com/aspnet/core/release-notes/aspnetcore-11 (updated 2026-11-23), "Server-Sent Events support in OpenAPI 3.2", and its include-metadata page, "an app that sets OpenApiVersion to an earlier version serializes the item schema as the x-oai-itemSchema extension instead"
turned-on: check 5 of issue 214 (ServerSentEventsTests), which reads a value object's payload schema where each line writes it
test: test/CodoMetis.TypeKit.Facts/KB071.cs
---

# KB-071. ASP.NET Core 11 describes a server-sent events response by one event's schema, `itemSchema` in OpenAPI 3.2 and `x-oai-itemSchema` below

For `TypedResults.ServerSentEvents` over `SseItem<T>`, under `text/event-stream`:

| | The response's content |
|---|---|
| ASP.NET Core 11, OpenAPI 3.2 | `"itemSchema": {"required":["data"],"type":"object","properties":{"data": T's schema,"event":{"type":"string"},"id":{"type":"string"}}}` |
| ASP.NET Core 11, OpenAPI 3.1 and 3.0 | the same object under `"x-oai-itemSchema"` |
| ASP.NET Core 10 | `"schema": {"$ref":"#/components/schemas/SseItemOfT"}`, the `SseItem<T>` type as a component |

On ASP.NET Core 11 `data` is the schema ASP.NET writes for `T` anywhere: a reference to `T`'s component, or its
inline schema for a built-in type, and it is built from `T` with no null, a `string` included. The schema
transformers run for it, so a transformer that describes `T` describes the payload; the object around it is not a
type's schema and no transformer is asked about it. On ASP.NET Core 10 the `SseItem<T>` component's `data` is a
property like any other, nullable where `T` is a reference type.

So a value object as the payload is its own component there, which holds the wrapped type's schema, on both lines.

Not measured: a plain `IAsyncEnumerable<T>` with an event type, a union payload (whose case names the release notes
say become an `enum` on `event`), and OpenAPI 2.0.
