---
verified: 2026-12-01
pins:
  - external SQL-Server 2022
  - Microsoft.EntityFrameworkCore.SqlServer 10.0.12
  - external EF-Core-SqlServer 11.0.0
source: https://learn.microsoft.com/sql/t-sql/data-types/time-transact-sql (its range, 00:00:00.0000000 through 23:59:59.9999999); EF's JsonTimeSpanReaderWriter at the tags v10.0.12 and v11.0.0 (https://github.com/dotnet/efcore/blob/v11.0.0/src/EFCore/Storage/Json/JsonTimeSpanReaderWriter.cs), which writes the format g and reads with TimeSpan.Parse; measured with plain EF Core 10.0.12 and 11.0.0 on SQL Server 2022 (16.0.4305.5, the mssql/server 2022 image), the column type, the refusal, the JSON text and what a query reads from it; reported upstream as https://github.com/dotnet/efcore/issues/39456, open on 2026-12-01 with the milestone 12.0.0
turned-on: the SQL Server query catalogue's TimeSpan cases (SqlServerQueryVariantTests, issue 81), whose 26 hours are refused in a column and read as 01:02:00 from a JSON column, the EF README's TimeSpan warning for SQL Server, and issue 163, which corrected the JSON text this entry stated
test: test/CodoMetis.TypeKit.Facts/KB051.cs
---

# KB-051. SQL Server's `time` holds less than a day, so a longer `TimeSpan` is refused in a column and misread in JSON

EF maps a `TimeSpan` to `time`. `SaveChanges` of `TimeSpan.FromHours(26)` into such a column throws a
`DbUpdateException` over SqlClient's `OverflowException`.

In a JSON column, `OwnsOne(…).ToJson()` and `ComplexProperty(…).ToJson()` alike, EF writes the value in .NET's
general short format, `"g"`, which is `[-][d:]h:mm:ss[.FFFFFFF]`: 26 hours are `{"Length":"1:2:00:00"}`, the days
parted from the hours by a colon, and not the `1.02:00:00` that `ToString()` prints. An entity read whole has
`1.02:00:00`, since EF parses the text itself, with `TimeSpan.Parse`. A query that reads the property sends
`CAST(JSON_VALUE([h].[Doc], '$.Length') AS time)`, and SQL Server takes the four parts of such a text for hours,
minutes, seconds and milliseconds:

- `Select(h => h.Doc.Length)` answers `01:02:00` for 26 hours, without an error, and `01:02:03.004` for `1.02:03:04`,
  written `"1:2:03:04"`.
- A filter compares that value: `Where(h => h.Doc.Length < TimeSpan.FromHours(2))` counts the 26-hour row, and
  `> TimeSpan.FromHours(2)` does not.
- A text SQL Server cannot read that way is an error when the query runs, a `SqlException`, "Conversion failed when
  converting date and/or time from character string": 30 days (`"30:0:00:00"`, no hour 30), a day or more with a
  fraction of a second (`"1:2:03:04.5"`), and a negative value (`"-2:00:00"`).

Under a day the text is `h:mm:ss`, `"23:00:00"`, which SQL Server reads as it was written.

EF Core 10.0.12 and 11.0.0 answer alike, each on SQL Server 2022 (16.0.4305.5) and 2025 (17.0.5065.9) and on Azure
SQL Edge (15.0.2000.1574), on 2026-12-01; EF Core 10.0.14, the version of the upstream report, answered the same for
the 26 hours on all three. Upstream this is [dotnet/efcore#39456](https://github.com/dotnet/efcore/issues/39456).
What a `TimeSpan` constant of a day or more becomes in a query, on a `time` column or beside such a `CAST`, is
[KB-088](KB-088-a-timespan-constant-of-a-day-or-more-loses-its-days-on-sql-server.md).
