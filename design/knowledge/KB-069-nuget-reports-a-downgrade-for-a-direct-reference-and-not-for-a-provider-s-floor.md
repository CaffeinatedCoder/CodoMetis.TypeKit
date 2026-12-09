---
verified: 2026-12-09
pins:
  - external .NET-SDK 11.0.101
  - external Microsoft.EntityFrameworkCore.Relational 11.0.0 within 11.0.0, TypeKit's net11.0 floor
  - external Microsoft.EntityFrameworkCore.Sqlite 10.0.16 within 10
  - external Microsoft.EntityFrameworkCore.SqlServer 10.0.16 within 10
  - external Npgsql.EntityFrameworkCore.PostgreSQL 10.0.4 within 10
  - external Microsoft.AspNetCore.OpenApi 11.0.0 within 11.0.0, TypeKit's net11.0 floor
source: measured 2026-11-29 on macOS arm64 with SDK 11.0.100, `net11.0` web projects on CodoMetis.TypeKit.EntityFrameworkCore and CodoMetis.TypeKit.AspNetCore 2.4.0-preview.1, packed from release/2.4.0 at e638ab5, whose `net11.0` dependency groups require Microsoft.EntityFrameworkCore.Relational 11.0.0 and Microsoft.AspNetCore.OpenApi 11.0.0, each restored with one lower reference at a time; the nuspecs of the packages named, read from the restored packages the same day; re-read 2026-12-09 with SDK 11.0.101 and the published 2.4.0-preview.3, whose `net11.0` groups require the same two at 11.0.0, each case restored with the 10 line's latest instead (10.0.16, Npgsql 10.0.4) and the SQLite and SQL Server cases built and run on runtime 11.0.1, and every row holds
turned-on: decision 136, the changelog's "Changed" for 2.4.0-preview.1 (who the higher floor on `net11.0` reaches), and the smoke test's `floors` consumer
test: none, a measurement of NuGet's restore; the consumer smoke test's `floors` consumer repeats the OpenAPI, EF Core and SQLite rows on every run of the pack lane
---

# KB-069. NuGet reports a downgrade only for a package the project references itself, so a `net11.0` project on Microsoft's EF Core 10 provider restores over EF Core 11 and fails when it runs

A library whose `net11.0` dependency group requires a package at 11.0.0 reaches a `net11.0` project that holds the
10 line in three different ways, by how the project holds it.

| The `net11.0` project references | Restore | Then |
|---|---|---|
| `Microsoft.AspNetCore.OpenApi` 10.0.12 | fails, `NU1605`: `-> Microsoft.AspNetCore.OpenApi (>= 11.0.0)` against `-> Microsoft.AspNetCore.OpenApi (>= 10.0.12)` | |
| `Microsoft.EntityFrameworkCore.Relational` 10.0.12 | fails, `NU1605`, for that package | |
| `Microsoft.EntityFrameworkCore` 10.0.12 | fails, `NU1605`, through `Microsoft.EntityFrameworkCore.Relational 11.0.0 -> Microsoft.EntityFrameworkCore (>= 11.0.0 && < 12.0.0-a)` | |
| both of them | fails, `NU1605` for the Relational package alone | |
| `Npgsql.EntityFrameworkCore.PostgreSQL` 10.0.3 and no other EF Core package | fails, `NU1107` (a version conflict), with `NU1608` | |
| `Microsoft.EntityFrameworkCore.Sqlite` 10.0.12 and no other EF Core package | succeeds, with no warning: the provider at 10.0.12 over `Microsoft.EntityFrameworkCore` and its Relational package at 11.0.0 | builds; at the provider's first use, `MissingMethodException` for `JsonTypeMapping..ctor(String, Type, Nullable<DbType>)` from `SqliteJsonTypeMapping` |
| `Microsoft.EntityFrameworkCore.SqlServer` 10.0.12 and no other | succeeds, the same mix | builds; at the first query, `TypeLoadException` for `Microsoft.EntityFrameworkCore.Query.SqlExpressionVisitor` |
| the SQLite provider and `Microsoft.EntityFrameworkCore.Design`, both 10.0.12 | succeeds, the same mix | not run |

**`NU1605` is a nearer reference below a farther requirement.** The project's own reference is the nearest there
is, so a direct reference below what a dependency requires is a downgrade, an error under the SDK's defaults. Two
dependencies that require different versions of a third are no downgrade: NuGet takes the higher one and says
nothing.

**Whether a provider objects is the provider's own range.** Microsoft's providers for EF Core 10 require
`Microsoft.EntityFrameworkCore.Relational` at their own version or later (10.0.12, and 10.0.16 for 10.0.16), with no
upper bound, so EF Core 11 satisfies them on paper. Npgsql's requires `[10.0.4, 11.0.0)` in 10.0.3 and
`[10.0.15, 11.0.0)` in 10.0.4, which EF Core 11 does not, and the restore fails. EF Core 11's own packages have an
upper bound (`[11.0.0, 12.0.0-a)`, and `[11.0.1, 12.0.0-a)` in 11.0.1), so the same mix one major later would fail
to restore.

**The sentence of `NU1605` is translated, its paths are not.** On a machine whose language is German the message
reads "Ein Downgrade des Pakets ... wurde festgestellt"; the lines with the two paths, `Host -> ... (>= 11.0.0)` and
`Host -> ... (>= 10.0.12)`, are the same in every language. A check reads the paths.

On `net10.0` the same packages restore with the 10 line, since the `net10.0` group requires 10.0.12. The published
2.3.1 packages, which have one asset, restore, build and run in a `net11.0` web project with EF Core 10.0.12, the
SQLite provider 10.0.12 and `Microsoft.AspNetCore.OpenApi` 10.0.12.

Not measured: a provider of another vendor, central package management with transitive pinning, and Linux or
Windows (CI runs the `floors` consumer on Linux).

**Every package pin is this fact's subject, so each says which line it is compared on.**
`Microsoft.EntityFrameworkCore.Sqlite` and `.SqlServer` 10.0.16 and `Npgsql.EntityFrameworkCore.PostgreSQL` 10.0.4
stand for what a `net11.0` project kept from 2.3.x references, so they are pinned `within 10`:
`docs-query due --nuget` lists them for a later patch of the 10 line and never for an 11. `Microsoft.EntityFrameworkCore.Relational`
and `Microsoft.AspNetCore.OpenApi` 11.0.0 are what TypeKit's `net11.0` groups require, not the newest of the 11 line,
so they are pinned `within 11.0.0` and no release lists them: they move with those floors, and the fact is re-read
when the floors move. Reviewed 2026-11-30 for 2.4.0-preview.1, again for 2.4.0-preview.2 and, on 2026-12-03, for
2.4.0-preview.3, and left as measured. Re-read 2026-12-09 at the 11.0.1 servicing release with the 10 line's latest
patches (10.0.16, Npgsql's 10.0.4) in place of 10.0.12 and 10.0.3: every row of the table holds with them, the same
codes and the same two exceptions (SQLite's as the inner exception of the `TypeInitializationException` for
`SqliteJsonTypeMapping`).
