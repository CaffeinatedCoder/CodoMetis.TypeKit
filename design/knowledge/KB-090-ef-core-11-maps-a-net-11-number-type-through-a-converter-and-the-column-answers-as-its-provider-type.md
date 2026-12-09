---
verified: 2026-12-09
pins:
  - external .NET-runtime 11.0.1
  - external Microsoft.EntityFrameworkCore.Sqlite 11.0.1
  - external Microsoft.EntityFrameworkCore.SqlServer 11.0.1
  - external Npgsql.EntityFrameworkCore.PostgreSQL 11.0.0
  - external SQL-Server 2022
  - external PostgreSQL 17
source: measured 2026-12-03 on macOS arm64 with EF Core 11.0.0 on runtime 11.0.0, a `Decimal128` property and a value object over one, with and without `UseTypeKit()`, on SQLite in memory (test/CodoMetis.TypeKit.Facts/KB090.cs, and NumberTypeConversionTests for the value object), and once by hand on PostgreSQL 17 (the postgres:17-alpine image, Npgsql 11.0.0) and SQL Server 2022 (the mssql/server 2022 image, default collation SQL_Latin1_General_CP1_CI_AS), the same models, values and queries; re-read 2026-12-09 at the 11.0.1 servicing release on runtime 11.0.1, KB090.cs with EF Core 11.0.1 on SQLite, and by hand with EF Core 11.0.1 on SQL Server 2022 (16.0.4305.5, the same image and collation) for the refusals, the column types and every answer of the table, all unchanged; PostgreSQL (Npgsql 11.0.0, still the newest) and the `.Value` rows were not re-run
turned-on: issue 388 (which configured conversion stores a value object over a number type EF Core 11 does not map), after issue 212 and decision 144 left EF Core as it is
test: test/CodoMetis.TypeKit.Facts/KB090.cs
---

# KB-090. EF Core 11 maps a .NET 11 number type through a converter the model names, and the column answers as its provider type

EF Core 11.0.0 has no type mapping for `Decimal32`, `Decimal64`, `Decimal128` or `BFloat16` on SQLite, PostgreSQL or
SQL Server: a property of one fails the model with "could not be mapped because it is of type 'Decimal128'"
(decision 144). Measured with `Decimal128`.

**A provider type alone is not enough.** `HasConversion<string>()` and `HasConversion<decimal>()` fail the model with
"could not be mapped because the database provider does not support this type. Consider converting the property
value ... using a value converter": EF has no built-in converter from `Decimal128`.

**A converter class maps it**, `ValueConverter<Decimal128, string>` or `ValueConverter<Decimal128, decimal>`, named
for one property with `HasConversion<TConverter>()` or for the type with
`configurationBuilder.Properties<Decimal128>().HaveConversion<TConverter>()`.

**A conversion for the type is none for a struct that wraps it.** With `Properties<Decimal128>().HaveConversion<…>()`
a property of a one-member struct over `Decimal128` is still refused, "of type 'Wrapper'". A value object is such a
struct: with `UseTypeKit()` the refusal is the same, and the converter has to be one for the value object,
`ValueConverter<Amount, string>`, per property or with `Properties<Amount>()`. That builds with and without
`UseTypeKit()`, and the application's converter is the one the property has.

What the column then answers, for the values 1.50, -2, 10, 1.505, 1E+40 and 1E-34 and a parameter of 1.5:

| | Text column | `decimal` column |
|---|---|---|
| Column type | SQLite `TEXT`, PostgreSQL `text`, SQL Server `nvarchar(max)` | SQLite `TEXT` under EF's `EF_DECIMAL` collation, PostgreSQL `numeric`, SQL Server `decimal(18,2)` |
| Read back | every value as written: `1.50`, `1E+40`, `1E-34` | SQLite `1.5`; PostgreSQL `1.50` and `1.505`; SQL Server `1.50`, and 1.505 as `1.51` |
| 1E+40 | kept | the write throws `DbUpdateException` over `OverflowException`, "Value was either too large or too small for a Decimal" |
| 1E-34 | kept | written as zero, no error |
| `== 1.5` | no row: `'1.50'` is not `'1.5'`, where in memory 1.50 equals 1.5 | the row |
| `> 1.5` | text order. SQLite and PostgreSQL answer 1.50, 10, 1.505, 1E+40 and 1E-34; SQL Server, under its collation, -2 too | 10 and 1.505, which SQL Server holds as 1.51 |
| `OrderBy` | text order: SQLite and PostgreSQL -2, 1.50, 1.505, 10, 1E+40, 1E-34; SQL Server puts -2 last | numeric |

With `HasPrecision(38, 10)` the `decimal` column is `decimal(38,10)` on SQL Server and `numeric(38,10)` on PostgreSQL:
1.505 is kept, every value reads back with ten decimals, and 1E-34 is still zero and 1E+40 still an overflow, since
both are lost in the converter's cast to `decimal`, before the column.

So no route is both lossless and a number to the database. Text keeps the value and compares wrongly with no error;
`decimal` compares rightly and keeps what a `decimal` holds, at the precision the column is given.

**`.Value` in a query is not translated under the application's converter**, with `UseTypeKit()` as without:
`Where(row => row.Number.Value == x)` and `OrderBy(row => row.Number.Value)` throw `InvalidOperationException`, "The
LINQ expression ... could not be translated", on all three providers. A comparison of the value object itself,
`row.Number == amount`, is translated to the column, as the table has it.

Not measured: `Decimal32`, `Decimal64` and `BFloat16` (the refusal is theirs too, decision 144; a converter for one
was not run), a `double` column, a key or an index over such a property, a compiled model, Native AOT, and a
migration.
