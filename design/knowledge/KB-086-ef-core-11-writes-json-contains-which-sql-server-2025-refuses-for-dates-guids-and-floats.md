---
verified: 2026-12-01
pins:
  - external EF-Core 11.0.0
  - Microsoft.EntityFrameworkCore.SqlServer 10.0.12
  - external SQL-Server 2025 (mcr.microsoft.com/mssql/server:2025-latest, 2026-12-01)
source: a model without TypeKit, an entity with List<int>, List<DateTime>, List<Guid> and List<double>, UseCompatibilityLevel(170), on SQL Server 2025's Linux image, the SQL read with ToQueryString and the queries run; https://learn.microsoft.com/ef/core/what-is-new/ef-core-11.0/whatsnew, "JSON_CONTAINS"; EF Core's SqlServerQueryableMethodTranslatingExpressionVisitor.TranslateContains on release/11.0
turned-on: issue 316, SqlServer2025ContainsTests, and the rewrite of Contains over a json collection of value objects in the EF satellite (JsonCollectionContains)
test: test/CodoMetis.TypeKit.Facts/KB086.cs
---

# KB-086. EF Core 11 writes `JSON_CONTAINS` at level 170, which SQL Server 2025 refuses for dates, Guids and floats

At compatibility level 170 both EF Core 10 and 11 store a primitive collection as SQL Server 2025's `json` type. EF
Core 11 then translates `Contains` over it, and `Any(e => e == x)`, which it turns into `Contains`, to
`JSON_CONTAINS([m].[Numbers], @number) = 1`. It chooses that by the CLR types: an item whose type isn't nullable, or a
collection whose element type isn't; otherwise it keeps `@x IN (SELECT value FROM OPENJSON(...))`. So `List<int>`
gets `JSON_CONTAINS` and `List<string>` keeps `OPENJSON`.

| Item | Answer |
|---|---|
| `int`, `long`, `decimal`, `bool`, an enum, `char` | the rows memory answers |
| `DateTime`, `DateTimeOffset`, `DateOnly`, `TimeOnly`, `Guid`, `double` | `SqlException`: "Argument data type datetime2 is invalid for argument 2 of json_contains function" (`datetimeoffset`, `date`, `time`, `uniqueidentifier`, `float`) |

An item EF writes as a literal, a constant in the query or in a query filter, is a text literal:
`JSON_CONTAINS([m].[Dates], '2026-01-10T00:00:00.0000000') = 1`. That answers no row for a `DateTime`, a
`DateTimeOffset` or a `TimeOnly`, without an error.

`Where(e => e == x).Any()` is left alone: it stays `EXISTS (SELECT 1 FROM OPENJSON(...) WHERE [d].[value] = @d)` and
answers as memory. EF Core 10 translates `Contains` over `OPENJSON` at level 170 too. EF Core 11's default level is
160 ([KB-053](KB-053-greatest-and-least-need-compatibility-level-160.md)), where none of this happens.

What a null finds is [KB-087](KB-087-ef-core-11-s-json-contains-finds-no-null.md).
