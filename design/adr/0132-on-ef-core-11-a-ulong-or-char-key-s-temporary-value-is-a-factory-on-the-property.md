# 0132. On EF Core 11, the temporary value of a key over `ulong` or `char` is a generator factory on the property

Date: 2026-11-28
Status: accepted

Context: 2026-11-28, issue #285; [EF Core](../ef-core.md). On EF Core 11,
[decision 114](0114-a-value-object-s-temporary-number-is-its-wrapped-type-s.md)'s route is gone. Decision 114 carried a value
generator factory in the `ConverterMappingHints` of the converter `UseTypeKit()` composes, which `CoreTypeMapping`
took into the value object's mapping, and noted that the property was `[Obsolete]` in EF Core 10: "A later EF that
removes it fails the tests that hold this, not silently." EF Core 11.0.0 removed the constructor parameter, the
`ValueGeneratorFactory` of the hints and of `CoreTypeMapping`, and the selector's read of it
(`ValueGeneratorSelector.Find`, compared at `v10.0.12` and `v11.0.0`). The published 2.3.1 package, compiled
against EF Core 10, throws `MissingMethodException` on EF Core 11 for the first value object mapped (#285).

Without a replacement, EF Core 11 chooses a generated value object's temporary number by the converter's provider
type (`ValueGeneratorSelector.TryCreate`, then `TemporaryNumberValueGeneratorFactory.Create`). That is right
wherever the column is of the wrapped type, and wrong in the two cases decision 114 names: a key over `ulong`
where the column is a `decimal` gets a negative temporary `decimal`, which throws `OverflowException` converted
back, and a key over `char` configured on add gets a character of a GUID string on SQL Server.

## Decision

**On the `net11.0` asset, a value object over `ulong` or `char` that EF generates on add gets
`WrappedTypeValueGeneratorFactory` on the property**, set by `ValueObjectValueGeneratorConvention` at the
convention's level, as a value object over a `Guid` or a `string` already does. The generator
asks the provider, at the first value, for the generator of a key of the wrapped type in a model of its own, and
converts its values. So the temporary values are the plain key's, by construction.

- **Only where EF generates the wrapped type's property**: generated on add, part of a key, and no foreign key
  but EF's own exceptions (`RequiresValueGenerator`, without its "or it has a factory"). A factory on a property
  makes EF generate for it, key or not, so a value object that is no key gets none (#288, below).
- A number keeps the factory beside a default or computed SQL value, where a `Guid` or a `string` is left to EF:
  a plain `ulong` key gets a temporary number there too, and a TPC key's sequence is such a default.
- The other numbers get no factory. EF's choice by the provider type is the plain key's wherever the column is
  of the wrapped type, and a factory on the property would come before HiLo for every one of them.
- **The `net10.0` asset is unchanged**: the hints, as decision 114 has them. The two assets differ in the three
  ways below, because EF differs, which decision 120's second rule ("a shared member behaves the same on both")
  does not reach: no member of this package changes.

**What differs on EF Core 11, measured:**

1. **SQL Server's HiLo is not chosen for a key over `ulong`**, where EF Core 10 chooses it. SQL Server's selector
   takes a factory on the property before HiLo (`SqlServerValueGeneratorSelector.TrySelect`), and EF Core 11
   leaves no place after it. The key gets a temporary value, and `SaveChanges` then fails on the column, which
   has no identity: loud, at the first insert. The way out is one line, which a test holds:
   `Property(e => e.Id).Metadata.SetValueGeneratorFactory((Type?)null)`, after which HiLo is chosen. A key over
   `ulong` with HiLo is refused by PostgreSQL's provider, plain or value object, so SQL Server is the one case.
2. **A `--nativeaot` compiled model gives a default `ulong` key its temporary value**, where it throws
   `OverflowException` on EF Core 10: a compiled model names a factory type, and could not write the delegate in
   the hints.
3. **So does a key whose converter the application names by hand**
   (`HasConversion<ValueObjectConverter<UInt64Key, ulong>>()`), for the same reason: the factory is the
   property's, whatever converter its mapping is built on.

Refused:

- **No replacement, and the `ulong` case documented as throwing.** It is decision 63's state, which decision 114
  left: a default key that throws at `Add` on two providers, against one configuration, HiLo on SQL Server over
  `ulong`, that fails at `SaveChanges` and has a one-line way out.
- **Reading the provider's HiLo annotation to leave such a key alone.** It names a provider's annotation, and
  discovery here is never by name.
- **Replacing or decorating `IValueGeneratorSelector`.** `UseTypeKit()` replaces nothing, and two packages that
  replace one EF service cannot be installed together.
- **Seeding EF's value generator cache.** It would come after HiLo, as the hints did, and rests on the cache's key
  and lifetime, which are EF's own.

## Evidence

EF Core 11.0.0, Npgsql 11.0.0 and SQL Server's provider 11.0.0, `net11.0`, macOS arm64, 2026-11-28. No database is
opened for the generator tests, as in decision 114.

- With the hints compiled out and nothing in their place, 18 tests fail on `net11.0`: `KeyGenerationTests` (4,
  `OverflowException` at `Add` on SQL Server and PostgreSQL, compiled model included), `KeyGenerationVariantTests`
  (3: `ulong` on both providers, `char` on SQL Server), `SqlServerKeyVariantTests` (11 key shapes over `ulong`).
- With the factory, all of them pass, and three tests changed their answer, which are the three differences above.
  With the factory withheld beside a default SQL value, the two TPC shapes of `SqlServerKeyVariantTests` still
  throw.
- The HiLo case on a database (Azure SQL Edge, 2026-11-29): the key's value at `Add` is temporary, and `SaveChanges`
  throws `DbUpdateException`, "Cannot insert the value NULL into column 'Id' ... column does not allow nulls". The
  plain `ulong` key is stored as 1, and so is the value object's on the `net10.0` asset.
- The weaving review of 2026-11-29 found the factory on every generated property, as the convention had it for a
  `Guid` and a `string` since 2.2.0. A value object over `ulong` that is no key, declared
  `ValueGeneratedOnUpdate()`, was stored as `9223372036854776809` on SQL Server where the plain property is stored
  as 0, with 0 on the entity; over `char`, as U+FF9A (#288). `GeneratedPropertyTests` holds a generated property
  that is no key to its plain twin on both targets, stored on SQLite: with the rule taken out again, 24 of its 70
  cases fail, 6 of them on `net10.0` (a `Guid` and a `string`).
- `KeyGenerationTests` holds each difference per target: HiLo pinned as not chosen on `net11.0` and chosen once
  the factory is cleared, the Native AOT compiled model and the converter named by hand as temporary values on
  `net11.0` and as throwing on `net10.0`. The key-generation classes pass on both targets (1226).

## Consequences

- [The EF Core note](../ef-core.md) and the package README say what differs on EF Core 11, and the changelog's
  "Changed" names the HiLo case with its way out.
- Decision 114 stands for the `net10.0` asset. When `net10.0` is dropped (3.0.0), this is the only route.
