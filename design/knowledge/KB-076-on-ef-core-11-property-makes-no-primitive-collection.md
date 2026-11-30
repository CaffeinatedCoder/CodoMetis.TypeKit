---
verified: 2026-11-29
pins:
  - external EF-Core 11.0.0
  - Microsoft.EntityFrameworkCore.Sqlite 10.0.12
source: a model without TypeKit, an entity with a List<string>, left to the convention, configured with PrimitiveCollection and configured with Property, on SQLite with EF Core 10.0.12 and 11.0.0, the column's text read by ADO.NET; https://learn.microsoft.com/ef/core/what-is-new/ef-core-11.0/breaking-changes (updated 2026-11-23), "Property no longer configures primitive collections"
turned-on: check 3 of issue 215 (CollectionVariantTests), whether a collection of value objects configured with Property is still stored as the wrapped type's is
test: test/CodoMetis.TypeKit.Facts/KB076.cs
---

# KB-076. On EF Core 11, `Property` on a collection member makes a scalar property, still stored as the same JSON text

| A `List<string>` member | EF Core 10 | EF Core 11 |
|---|---|---|
| left to the convention | a primitive collection | a primitive collection |
| `PrimitiveCollection(e => e.Tags)` | a primitive collection | a primitive collection |
| `Property(e => e.Tags)` | a primitive collection | a scalar property, `IsPrimitiveCollection` false, with no element type |

In every cell the column is one text column, SQLite's `TEXT`, and `["a","b"]` is what it holds and what is read back.
On EF Core 11 the scalar is converted by EF's own `CollectionToJsonStringConverter`, which writes each element
through the element type's mapping. What the member loses as a scalar is what a query does with a primitive
collection: its elements are no longer a table expression.

So a collection of value objects is stored the same in all three, as the same collection of the wrapped type is,
and the column is neither dropped nor left without a converter.

Not measured: the provider-native arrays of PostgreSQL beyond the column's type, and a query over the scalar.
