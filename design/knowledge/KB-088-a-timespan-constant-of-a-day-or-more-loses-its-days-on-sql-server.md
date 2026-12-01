---
verified: 2026-12-01
pins:
  - external SQL-Server 2022
  - Microsoft.EntityFrameworkCore.SqlServer 10.0.12
  - external EF-Core-SqlServer 11.0.0
source: measured with plain EF Core 10.0.12 and 11.0.0, the SQL from ToQueryString with no server and the query run on SQL Server 2022 (16.0.4305.5, the mssql/server 2022 image); EF's SqlServerTimeSpanTypeMapping at the tags v10.0.12 and v11.0.0 (https://github.com/dotnet/efcore/blob/v11.0.0/src/EFCore.SqlServer/Storage/Internal/SqlServerTimeSpanTypeMapping.cs), whose literal is the value formatted as hh, mm and ss; reported as https://github.com/dotnet/efcore/issues/39222 and answered by https://github.com/dotnet/efcore/pull/39364, merged to main on 2026-10-22 with the milestone 12.0-preview1
turned-on: issue 163, the EF README's sentence for SQL Server that a TimeSpan constant of a day or more is compared as its time of day until EF Core 12, and SqlServerTimeSpanConstantTests, which holds a value object over a TimeSpan to the plain column's SQL, rows and refusal there
test: test/CodoMetis.TypeKit.Facts/KB088.cs
---

# KB-088. On SQL Server a `TimeSpan` constant of a day or more becomes a `time` literal without its days, and the same value as a parameter is refused

EF's SQL Server provider writes a `TimeSpan` constant as a `time` literal of its hours, minutes, seconds and
fraction alone, the format `hh\:mm\:ss`. The days are not in it, and neither is the sign:

| In the query | In the SQL |
|---|---|
| `Where(s => s.Length < TimeSpan.FromHours(30))` | `WHERE [s].[Length] < '06:00:00'` |
| `Where(s => s.Length != TimeSpan.FromDays(1))` | `WHERE [s].[Length] <> '00:00:00'` |
| `Where(s => s.Length < new TimeSpan(3, 0, 0, 1, 500))` | `WHERE [s].[Length] < '00:00:01.5'` |
| `Where(s => new[] { TimeSpan.FromHours(30), TimeSpan.FromHours(7) }.Contains(s.Length))` | `WHERE [s].[Length] IN ('06:00:00', '07:00:00')` |
| `Where(s => s.Length > TimeSpan.FromHours(-1))` | `WHERE [s].[Length] > '01:00:00'` |
| `Where(s => s.Length < new TimeSpan(23, 59, 59))` | `WHERE [s].[Length] < '23:59:59'` |

So the query runs and answers for another value, without an error: over the rows 5, 7 and 23 hours of a `time`
column, `< TimeSpan.FromHours(30)` answers the 5-hour row alone, where every row is under 30 hours. `EF.Constant` of
a captured value is the same literal.

The same value as a parameter, `Where(s => s.Length < limit)` with a captured `limit` of 30 hours or of minus one,
throws `OverflowException` when the query runs, SqlClient's "SqlDbType.Time overflow"; `ToQueryString` shows it as
`DECLARE @limit time = '06:00:00'`, the literal again.

**Per version, on 2026-12-01.** `Microsoft.EntityFrameworkCore.SqlServer` 10.0.12 (Microsoft.Data.SqlClient 6.1.6)
and 11.0.0 (SqlClient 7.1.1) answer alike, the SQL and the rows and the refusal, each on SQL Server 2022
(16.0.4305.5), SQL Server 2025 (17.0.5065.9) and Azure SQL Edge (15.0.2000.1574). So did 10.0.14 (SqlClient 6.1.7)
for the 30 hours on all three. EF Core 11.0.0 does not have the upstream fix: its `GenerateNonNullSqlLiteral` is
10.0.12's.

**Until EF Core 12.** [dotnet/efcore#39222](https://github.com/dotnet/efcore/issues/39222) reports the lost sign,
and [dotnet/efcore#39364](https://github.com/dotnet/efcore/pull/39364) answers it on `main`, which is
12.0.0-alpha: there `GenerateNonNullSqlLiteral` throws `OverflowException` for a constant below zero or of a day or
more, so the query is refused where it answered wrong. That is read from the source at the merge commit `38b28f5`
and not run, since no EF Core 12 package was measured.

**Re-check when TypeKit moves to EF Core 12.** `KB088` fails there on its first assertion if the fix ships. Then
this entry says which versions lose the days and which throw, its test holds each, and the EF README's sentence
"until EF Core 12" (the claim `E17-timespan-constant-as-time-of-day`) and `SqlServerTimeSpanConstantTests` are
corrected with it. What a query reads from a `TimeSpan` in a JSON column is
[KB-051](KB-051-sql-server-s-time-holds-less-than-a-day.md), which the fix does not touch.
