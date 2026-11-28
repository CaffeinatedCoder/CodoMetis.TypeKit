---
verified: 2026-11-28
pins:
  - external SQL-Server 2022
  - Microsoft.EntityFrameworkCore.SqlServer 10.0.12
source: https://learn.microsoft.com/sql/t-sql/functions/logical-functions-greatest-transact-sql ("If one or more arguments aren't NULL, then NULL arguments are ignored during comparison"), measured with plain EF Core at compatibility level 160 on the mssql/server 2022 image
turned-on: the SQL Server query catalogue's Greatest and Least cases over a nullable value (SqlServerQueryVariantTests, issue 215), which EF Core 11 translates at its default compatibility level, so their answers are compared with memory's for the first time
test: test/CodoMetis.TypeKit.Facts/KB064.cs
---

# KB-064. SQL Server's `GREATEST` and `LEAST` leave a NULL argument out

`Select(m => EF.Functions.Greatest(m.Left, 7))` over the rows NULL and 10 answers `7, 10` on SQL Server, and
`Least` answers `7, 7`: the row without a value answers the other argument. In memory, and on SQLite, whose `max`
and `min` of two arguments answer NULL when either is, that row answers no value. PostgreSQL's `GREATEST` and
`LEAST` leave a NULL out as SQL Server's do.

EF translates the two on SQL Server from compatibility level 160
([KB-053](KB-053-greatest-and-least-need-compatibility-level-160.md)), which is EF Core 11's default level and was
not EF Core 10's. So on EF Core 10 the catalogue saw these cases refused at the default level, and only compared
their SQL at 160; on EF Core 11 they answer, and the answer differs from memory's by this alone, for the wrapped
type as for the value object over it.
