---
verified: 2026-12-01
pins:
  - external EF-Core 11.0.0
  - Microsoft.EntityFrameworkCore.SqlServer 10.0.12
  - external SQL-Server 2025 (mcr.microsoft.com/mssql/server:2025-latest, 2026-12-01)
source: a model without TypeKit, an entity with a List<int?> holding [7, null] and [7], UseCompatibilityLevel(170), on SQL Server 2025's Linux image, Contains(null) and Where(n => n == null).Any() run; EF Core's TranslateContains on release/11.0 notes "JSON_CONTAINS doesn't allow searching for null items" (dotnet/efcore#37715)
turned-on: issue 316, SqlServer2025ContainsTests, and the refusal of Contains over a json collection of a nullable struct value object (JsonCollectionContains)
test: test/CodoMetis.TypeKit.Facts/KB087.cs
---

# KB-087. EF Core 11's `JSON_CONTAINS` finds no null

At compatibility level 170, `m.Numbers.Contains(none)` over a `List<int?>`, with `none` a null, is translated to
`CASE WHEN NULL IS NULL THEN NULL ELSE JSON_CONTAINS([m].[Numbers], @none) END = 1` and answers no row. Memory answers
the rows whose list holds a null, and so does `m.Numbers.Where(n => n == none).Any()`, an `EXISTS` over `OPENJSON` with
`[n].[value] IS NULL`. EF Core 10 answers those rows with `Contains` at the same level.

The same holds for any element type EF sends to `JSON_CONTAINS` ([KB-086](KB-086-ef-core-11-writes-json-contains-which-sql-server-2025-refuses-for-dates-guids-and-floats.md)).
