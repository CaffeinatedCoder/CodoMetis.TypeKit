# 0149. On ASP.NET Core 11, `deprecated`, arrays and `AddValidation` are ASP.NET's own over a value object, and documented

Date: 2026-12-01
Status: accepted

Context: 2026-12-01, issue #317; [OpenAPI](../openapi.md). ASP.NET Core 11 writes `[Obsolete]` as `deprecated: true`,
names an array in a generic type's component `ArrayOf` and its element, and validates a minimal-API body with
`AddValidation()` before the endpoint runs. Measured over value objects on both lines and every document version, with
`InlineValueObjects` on and off (`DeprecatedPropertyTests`, `ArrayComponentTests`, and
`test/CodoMetis.TypeKit.AspNetCore.Validation.Tests`):

- **`deprecated`** sits on the property, beside the value object's `$ref` in 3.1 and 3.2, and inline with
  `InlineValueObjects`; the component is not deprecated. OpenAPI 3.0 allows nothing beside a reference, and
  Microsoft.OpenApi writes a 3.0 reference alone, so there the property loses it, where a `Guid` property keeps it; a
  property whose type is any other component loses it the same way.
- **Arrays** are the wrapped type's: inline on their own, and in a generic type's name the element's
  (`ArrayPageOfArrayOfProbeId` beside `ArrayPageOfArrayOfGuid`; `ArrayPageOfProbeId[]` on ASP.NET Core 10).
- **`AddValidation()`** walks the body's own types, lists included, and never into a value object; a valid body
  reaches the endpoint unchanged. A data-annotation attribute on a value-object property is checked against the value
  object: `[Range]` works through the generated type converter, `[StringLength]` and `[MaxLength]` fail every
  request, a 400 carrying the attribute's exception on ASP.NET Core 10 and the exception itself, a 500, on 11.

## Decision

**Nothing is changed in the satellite; each difference is documented in the AspNetCore README** and held by a test.

- **3.0's lost `deprecated` is not rewritten** to `allOf: [{ $ref }]` with `deprecated` beside it. That changes the
  shape every 3.0 client reads for one keyword, and ASP.NET loses it for its own components alike. The README names
  `InlineValueObjects` or 3.1 as the way to keep it.
- **A length attribute on a value-object property is not refused** by an analyzer here: the README already says rules
  belong in `Create`, and both lines fail loudly on the first request. A rule for it is an analyzer change, for the
  analyzers' own issue.
- **The validation tests are a project of their own.** `AddValidation()` turns on ASP.NET's validation generator for
  every endpoint of the compilation, and it emits code that does not compile for the generic endpoints of
  `CodoMetis.TypeKit.AspNetCore.Tests` (CS0246, ASP0034).
