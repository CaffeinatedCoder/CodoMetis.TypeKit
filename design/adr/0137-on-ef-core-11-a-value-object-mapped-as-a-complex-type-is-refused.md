# 0137. On EF Core 11, a model that maps a value object as a complex type is refused

Date: 2026-11-29
Status: accepted

Context: 2026-11-29, issue #301, found by check 1 of issue #215; [EF Core](../ef-core.md). EF Core 11 allows a key
and an index on a member of a complex type, and its own example is `HasKey(c => c.CustomerId.Value)`. It takes a
property path, by lambda or by name, and maps whatever is before the last member as a complex type. `.Value` is how
TypeKit's documents read a value object in a query, so a consumer writes `HasKey(o => o.Id.Value)` or
`HasIndex(o => o.Code.Value)` over a value object, and EF Core 11 then holds the value object as a complex property
with the one member `Value`.

## Decision

**On the `net11.0` asset, `UseTypeKit()` refuses a model in which a value object is a complex property**, at any
depth, when the model is finalized (`ValueObjectAsComplexTypeConvention`). The `InvalidOperationException` names the
entity, the path, the value object and what it wraps, says which configuration does this on EF Core 11, and names
the fix: the value object itself, `HasKey(e => e.Id)` or `HasIndex(e => e.Code)`. It ends with the link to the EF
Core README's "Keys".

- **Only a value object as the complex type.** A complex type that has a value-object member is mapped as before,
  the member a converted column, and the member may be the key or in an index (`HasKey(e => e.Identity.Id)`).
- **The `net10.0` asset is unchanged.** EF Core 10 refuses the path itself (`ArgumentException`, "is not a valid
  member access expression"), and an explicit `ComplexProperty(e => e.Id)` over a value object is refused by EF on
  both lines ("has no properties defined"). So no model that works on EF Core 10 is refused by this, and nothing
  that 2.3.1 does changes there.
- **Read from the attribute**, as every discovery here: `GeneratedValueObjectAttribute` on the complex type's CLR
  type.

Refused:

- **Leaving it to EF.** The model builds, creates its table, saves, reads and filters. That is the case this
  repository counts worst: a satellite that falls back to the framework's default with no error. The column is
  `Id_Value`, which a migration renames; the same type is a converted column in the next property; and every rule
  that asks whether a column is TypeKit's no longer reaches it: a key generated as the wrapped type's, the temporary
  value of a `ulong` key ([decision 132](0132-on-ef-core-11-a-ulong-or-char-key-s-temporary-value-is-a-factory-on-the-property.md)),
  a hand-written operator or ordering refused in a query.
- **Translating the path to the value object's own property.** EF has made the complex property by the time a
  convention runs, with the application's configuration source. Removing it and keying the entity by the property
  instead would undo what the application wrote, and a path the application meant, a complex type of its own that is
  no value object, could not be told from this one by anything but the attribute, which is the test the refusal uses.
- **Refusing on the `net10.0` asset too.** Nothing reaches the convention there by the path, and a model an
  application configured member by member (`ComplexProperty(e => e.Id, c => c.Property(v => v.Value))`) may work
  today. A minor does not refuse a model that works.
- **A warning.** EF's own model validation logs warnings nobody reads at start-up, and the column is created anyway.

## Evidence

EF Core 11.0.0, SQLite, Npgsql 11.0.0 and SQL Server's provider 11.0.0, `net11.0`, macOS arm64, 2026-11-29.

- `HasKey(e => e.Id.Value)` over a value object on an `int`, with `UseTypeKit()`: `CREATE TABLE … "Id_Value" INTEGER
  NOT NULL CONSTRAINT … PRIMARY KEY AUTOINCREMENT`; the model has the complex property `Id` and the key `Value` with
  no converter; two rows saved and read back as 1 and 2; `Where(k => k.Id.Value == 2)` and
  `Where(k => k.Id == ProbeCount.From(1))` translate to `"Id_Value" = …`. The same for a validated value object over a
  string and a record class.
- `HasIndex(e => e.Other.Value)` beside a value-object key: `"Id"` with TypeKit's converter and `"Other_Value"`
  without, one type two ways in one table. `HasIndex("Other.Value")` the same.
- Without `UseTypeKit()` the same key builds the same complex property (`ValueObjectAsComplexTypeTests`' control), so
  the path is EF's.
- With the convention, `ValueObjectAsComplexTypeTests` refuses five ways of writing the path (a key, an index, an
  alternate key, a composite index, an index inside a complex type) for five shapes on three providers, and holds
  that naming the value object builds with its converted column, a complex type's member in an index included. With
  the convention taken out, its 75 refusal cases fail.

Not measured: a closed set reached through `.Name`, which EF Core 11 would take the same way.

## Consequences

- The EF Core README's "Keys" says to name the value object in a key or an index, with a claim, and the changelog's
  "Fixed" names the refusal.
- When `net10.0` is dropped (3.0.0), the refusal is the only behaviour, and an explicit member-by-member complex
  mapping of a value object is refused with it.
