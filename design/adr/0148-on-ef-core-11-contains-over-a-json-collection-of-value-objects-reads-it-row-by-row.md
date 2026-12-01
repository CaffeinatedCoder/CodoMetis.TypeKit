# 0148. On EF Core 11, `Contains` over a json collection of value objects reads it row by row

Date: 2026-12-01
Status: accepted

Context: 2026-12-01, issues #316 and #325; [EF Core](../ef-core.md). At compatibility level 170 (SQL Server 2025), EF
Core 10 and 11 store a primitive collection as the `json` type, and EF Core 11 translates `Contains` over it to
`JSON_CONTAINS`, choosing that path by whether the item's and the element's CLR types are nullable. A value object's
nullability is not the wrapped type's: a struct over `string` took `JSON_CONTAINS` where `string` keeps `OPENJSON`, and
its `Contains(null)` answered no row where `string` answers the rows holding a null; a record class over `int` took
the other path than `int`. Over the wrapped type too, SQL Server 2025 refuses `JSON_CONTAINS` for six types and the
function finds no null ([KB-086](../knowledge/KB-086-ef-core-11-writes-json-contains-which-sql-server-2025-refuses-for-dates-guids-and-floats.md),
[KB-087](../knowledge/KB-087-ef-core-11-s-json-contains-finds-no-null.md)). EF Core 11 turns `Any(e => e == x)` into
the same `Contains`; it leaves `Where(e => e == x).Any()` alone, an `EXISTS` over `OPENJSON`.

## Decision

**On the `net11.0` asset, an interceptor rewrites `Contains` over a primitive collection of value objects whose column
is `json` to `Where(e => e == x).Any()`** (`JsonCollectionContains`), before EF translates the query, and in a query filter when the model is built (`JsonCollectionContainsQueryFilterConvention`): `Enumerable.Contains`,
`List<T>`, `IList<T>` and `ICollection<T>`'s `Contains`, and `MemoryExtensions.Contains` over an array. So every kind
answers as memory does, a null included, where the wrapped type answers EF's `JSON_CONTAINS` (`SqlServer2025ContainsTests`).

- **Only where the column is `json`.** Read from the model, the property's column type: no provider or level is
  looked up by name. Elsewhere the SQL stays the wrapped type's, which every other catalogue compares.
- **A collection of a nullable struct value object, `List<OrderId?>`, is refused there**, naming the collection and
  the value object, with `Where(e => e == value).Any()` as the way out. The rewrite needs `Where` and `Any` over
  `OrderId?`; the typed visitor hands the rewrite `OrderId` and no way to name its `Nullable` without
  `MakeGenericMethod`, which the package's Native AOT rule forbids. The refusal only meets a model at level 170, which
  EF Core 11 does not assume (its default is 160).
- **The `net10.0` asset is unchanged.** EF Core 10 translates `Contains` over `OPENJSON` at level 170, as memory answers.
- **A captured list, `ids.Contains(o.Id)`, is not touched.** EF translates it to `IN` with a parameter per value, as the
  wrapped type's.

Refused:

- **Leaving it to EF.** A struct over `string` answered wrong rows silently where its wrapped type answers right.
- **`Any(e => e == x)`** as the rewrite: EF Core 11 turns it back into `JSON_CONTAINS` (measured).
- **Rewriting on every provider.** The SQL of every other catalogue would leave the wrapped type's for no difference in
  rows.

Not covered: a collection inside a JSON-mapped complex or owned type, whose column is the document's, not the
collection's.
