---
verified: 2026-12-02
pins:
  - Microsoft.AspNetCore.OpenApi 10.0.12
  - external ASP.NET-Core 11.0.0
source: OpenApiSchemaService.ResolveReferenceForSchema and UnwrapOpenApiSchema read at the tags v10.0.0, v10.0.12 and v11.0.0 (https://github.com/dotnet/aspnetcore/blob/v10.0.12/src/OpenApi/src/Services/Schemas/OpenApiSchemaService.cs), and a fix attempt for issue 365 that placed an OpenApiSchemaReference to a DTO's component inside the DTO's own patch schema, whose test host overflowed the stack in ResolveReferenceForSchema while the request body was resolved, in this repository's test run on 2026-12-02
turned-on: issue 365, PatchSchemaTransformer ending a recursive patch at {} rather than at a reference to the DTO's component
test: none, the behaviour is a stack overflow, which no test can observe without taking its host down
---

# KB-089. ASP.NET's OpenAPI reference resolution follows a reference a transformer placed to its target, and changed within 10.0's servicing

`OpenApiSchemaService.ResolveReferenceForSchema` turns the schemas a document's operations use into components and
references. It starts with `UnwrapOpenApiSchema`, which hands back an `OpenApiSchemaReference`'s target, and then walks
that target's `anyOf`, `properties`, `allOf`, `oneOf`, `additionalProperties`, `items` and `not`. A reference that a
schema transformer put in a schema is followed the same way, so one that reaches the schema it sits in is walked
without end: the run overflowed the stack there.

The resolution is internal and changed in servicing:

| Version | How a recursive type ends |
|---|---|
| 10.0.0 | The exporter's `$ref` is kept as metadata, the internal key `x-ref-id` beside `x-schema-id`, and resolution turns it into a reference without descending. `anyOf` is walked only under a schema with an `x-schema-id`. |
| 10.0.12, 11.0.0 | No `x-ref-id`. A schema with an `x-schema-id` is registered as a component before its children are walked, and met again it answers the reference it registered. `anyOf` is always walked. |

So a transformer can't end a recursion with a reference by any public means that holds across the versions TypeKit
supports: a reference is walked, and the metadata that ends one is internal and has already changed once. A patch of
a DTO that holds a patch of itself ends at `{}` where it repeats, as ASP.NET writes a recursive type it inlines.
