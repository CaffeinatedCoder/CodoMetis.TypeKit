---
verified: 2026-11-28
pins:
  - external SQL-Server 2022
  - Microsoft.EntityFrameworkCore.SqlServer 10.0.12
source: https://learn.microsoft.com/sql/t-sql/queries/select-order-by-clause-transact-sql ("Null values are treated as the lowest possible values"), measured with plain EF Core on the mssql/server 2022 image
turned-on: the SQL Server query catalogue's MinBy cases over a nullable value (SqlServerQueryVariantTests, issue 215), which EF Core 11 translates, and which SQLite cannot second where it orders no ulong and no DateTimeOffset
test: test/CodoMetis.TypeKit.Facts/KB065.cs
---

# KB-065. SQL Server orders NULL before every value, so the first row by a nullable column is the one without a value

`OrderBy(m => m.Left).First()` over the rows 10, NULL and 7 answers the row without a value on SQL Server. In memory,
`MinBy(m => m.Left)` leaves a row without a key out and answers 7.

EF Core 11 translates `MinBy` to that ordering, where EF Core 10 refuses it. So on SQL Server a `MinBy` over a
nullable value answers the row without one, for the wrapped type as for the value object over it. SQLite orders NULL
first too and answers the same, which is how the catalogue accepts it for most kinds; it refuses to order a `ulong`
or a `DateTimeOffset`, where this fact stands alone. `MaxBy` is not touched: NULL is never the greatest.
