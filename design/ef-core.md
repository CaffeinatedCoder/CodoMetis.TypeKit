# EF Core

- **Materializer.** An interface in `CodoMetis.TypeKit.ValueObjects`:
  `IValueObjectMaterializer<TSelf,T> { static abstract TSelf Materialize(T value); }`. The aspect
  implements it **explicitly**, so it is invisible on the type's public surface and reachable only
  through a constrained generic. Documented contract: *skips validation; for values this
  application wrote itself; never call it on input.* CMTK0004 enforces who may call it.
- **One pair of conversions.** `ValueObjectConverter<TVO,T> : ValueConverter<TVO,T>`, public so a
  property can also name it explicitly. Its expressions call its own public static
  `ProviderValue` and `Materialize`: an expression tree cannot call a static abstract member
  directly (CS8927), and EF's compiled model writes the expressions out as C# in the application's
  assembly, where an internal helper did not compile ([Native AOT](native-aot.md)). `UseTypeKit()` composes a plain
  `ValueConverter<TVO,T>` over the same expressions, the type the compiled model recreates, because a
  precompiled query casts a property's converter to its design-time type.
- **No per-type comparer.** A `readonly record struct` already has value equality, and EF's default
  comparer uses it. A test pins that it agrees with comparing `.Value`.
- **Application (decided 2026-09-27, spikes/EfMapping).** `optionsBuilder.UseTypeKit()` registers
  an options extension. The name is deliberately not value-object specific, so a later `Option<T>`
  column mapping can join it. It adds an `IRelationalTypeMappingSourcePlugin` that answers any
  `IValueObject<TSelf, T>` with the provider's mapping for `T` and the converter composed onto it.
  EF consults it per CLR type wherever it maps one: property discovery, keys, foreign keys,
  primitive-collection elements, query parameters. The lookup's facets are passed on. The plugin
  composes the JSON reader/writer itself, with both types known through the attribute's visitor:
  EF's own composition uses `MakeGenericType`, which it refuses under Native AOT, where a precompiled
  query still maps a value-object parameter at run time.
  - Not a replaced `IValueConverterSelector`: it maps the same, but a second library replacing the
    selector (as strongly-typed-id guides recommend) would take it away, and the resulting model
    error does not name the cause. Plugins are additive. This was first decided the other way on
    an unmeasured assumption, and reversed by the spike the same day.
  - Not a pre-convention: `Properties<T>()` needs the list of types up front, which means a scan.
  - An application that builds EF's internal service provider calls
    `AddEntityFrameworkTypeKit()` on that service collection instead.
- **Translators.** `ValueObjectMemberTranslatorPlugin` / `ValueObjectMethodCallTranslatorPlugin`
  are registered by the same options extension, so a consumer wires nothing else. A column
  operand is **re-typed** as the wrapped type, keeping the column's store type, rather than cast:
  `Convert` produced `o."Code"::text = 'ABC'`, which PostgreSQL discards but which is not a no-op
  everywhere (on SQL Server, a cast to `nvarchar(max)` can stop an index seek). Any other operand
  is still converted. The method translator acts only on a method whose signature is the unwrap,
  from a value object (or its `Nullable`) to what it wraps: the attribute is public, and a
  hand-marked `Length(this ProbeCode)` was translated as the column (`o."Code" = '3'`). Any other
  method carrying it is left to EF, which refuses the call.
  - **Only on TypeKit's converter (decided 2026-10-13, [decision 56](adr/0056-value-translated-only-through-typekit-converter.md)).**
    A column the application maps with its own `HasConversion` stores its own representation, and
    `.Value` re-typed as the wrapped type queried the wrong one: `StartsWith("a")` against `"C:abc"`
    answered no row. The translators act only where the operand's to-provider expression is
    `ValueObjectConverter<,>.ProviderValue`, composed with an enum's converter where there is one,
    which holds in a compiled model too; anywhere else EF refuses a query that filters, orders, groups
    or aggregates by `.Value`. A final `Select` or `Distinct` of it EF evaluates in memory, after the
    application's converter has read the value object, and answers correctly (measured 2026-10-15, the
    EF variant catalogue).
  - **A hand-written ordering is refused in a query (decided 2026-10-13, [decision 57](adr/0057-hand-written-ordering-refused-in-query.md)).**
    EF translates a comparison, an ordering and `Min`/`Max` to the column's order, not to a
    hand-written `CompareTo`. The comparable aspect marks such a type `[HandWrittenOrdering]`, and an
    `IQueryExpressionInterceptor` that `UseTypeKit()` registers refuses those operators on it,
    `Queryable`'s and `Enumerable`'s over a navigation alike, before translation, naming the value
    object; ordering by `.Value` stays allowed. EF adds a query filter after the interceptor has seen
    the query, so `HasQueryFilter(r => r.Rank > From(2))` kept the column's rows (2.0.0's review); a
    model-finalized convention refuses such a filter, named or not, naming the entity type, when the
    model is built (and so at `dbcontext optimize` and `migrations add`). A comparison in a filter that
    reads neither the entity nor a query is left alone: EF evaluates it in memory, by `CompareTo`
    (measured: `Floor > From(2)` on the context kept the rows memory keeps).
  - **An operator is the wrapped type's arithmetic, or refused (decided 2026-10-30, [decision 123](adr/0123-a-hand-written-operator-is-refused-in-a-query.md) and [decision 124](adr/0124-an-operator-in-a-query-is-the-wrapped-type-s-arithmetic.md)).**
    EF translates an operator node as the database's arithmetic over its operands and never calls the
    method. For a generated operator between two value objects that is right where TypeKit's converter
    stores the column, and added the texts where the application's own stores `"M:" + value`; with another
    operand or result it applied the value object's converter to the other side and threw (#186). An
    interceptor, and a finalizing convention for query filters, rewrites every generated operator marked
    `[TranslatedAsWrappedArithmetic]` to the wrapped type's operator over `ProviderValue` of each
    value-object operand, its result wrapped by `ValueObjectConverter<,>.Materialize`, which the method
    translator re-types as the value object with its mapping for the same store type; unary `+` of a number
    is the operand. Any other arithmetic, bitwise or shift operator a value object declares, `&&` and `||` over its
    `&` and `|` included, is hand-written, and refused naming the value object (#187), in a filter when the model is built. The database's
    arithmetic, and `.Value` of it, is re-typed, not cast, through a `?:`, a `??`, `MAX`, `MIN` and a subquery of
    one value too: a cast to the column's store type, SQL Server's default `decimal(18,2)`, read
    `(o.Price / 32m).Value` over 5 as 0.16 where memory reads 0.15625. An optional operand is checked, so EF's
    computing the last `Select` in memory reads null where the operator does.
  - **A null passes no comparison in a query (decided 2026-10-15, [decision 98](adr/0098-a-null-passes-no-comparison-in-a-query.md)).**
    A record class's generated operators sort null first, so `null < x` is true in memory, and SQL's
    `"N" < @x` leaves the null row out, as for the underlying type's nullable column. Not refused: a
    guard cannot tell a nullable record-class property from a required one by its type, and the answer
    is the underlying type's. The EF README and `docs/ef-core.md` say so, with
    `r.N == null || r.N < x` to keep the null rows.
  - **The element of a primitive collection is converted, not re-typed (decided 2026-09-28).** EF
    infers a collection's element mapping from the columns that read its table expression (`unnest`,
    `json_each`, `OPENJSON`, `VALUES`), and a re-typed element column handed it the wrapped type's
    mapping for a collection of value objects: `o.Tags.Any(t => t.Value == "x")` and
    `ids.Any(i => i.Value == o.Id.Value)` threw during translation on PostgreSQL and SQLite. EF 10's
    `ColumnExpression` no longer knows its table, so the element column is recognised by the name
    every relational provider gives it, `value`; the name only chooses between two correct
    translations, and a table column named `Value` gets the cast (`t.value::text = 'x'`).
- **A value object is never EF's complex type (decided 2026-11-29, [decision 137](adr/0137-on-ef-core-11-a-value-object-mapped-as-a-complex-type-is-refused.md)).**
  EF Core 11 takes a property path in a key or an index and maps what is before the last member as a complex type, so
  `HasKey(e => e.Id.Value)` made a value object one, in a column `Id_Value`, with no converter and no error. On the
  `net11.0` asset a finalizing convention refuses a model that holds a value object as a complex property, at any depth,
  and names the path and `HasKey(e => e.Id)`. A value object as a member of a complex type is mapped as anywhere, and
  may be its key or in its index (`KeyShapes`' `ComplexTypeMember`).
- **Collections on EF Core 11 (measured 2026-11-29, issue 215).** A list or an array of value objects is the column
  the same collection of the wrapped type is, with the same stored text, whether the convention, `PrimitiveCollection`
  or `Property` configures it; `Property` makes a scalar on EF Core 11 and no primitive collection, for the wrapped
  type as well ([KB-076](knowledge/KB-076-on-ef-core-11-property-makes-no-primitive-collection.md)). A value object
  in a complex collection mapped to JSON, which EF Core 11 prefers to an owned one, is written and read as its
  wrapped type, and so in the owned one (`CollectionVariantTests`). An array over `byte` is the one difference by
  design: `byte[]` is a binary column, and an array of value objects is a collection.
- **`Contains` over a json collection (EF Core 11, decided 2026-12-01, [decision 148](adr/0148-on-ef-core-11-contains-over-a-json-collection-of-value-objects-reads-it-row-by-row.md)).**
  At compatibility level 170 a primitive collection is `json` and EF Core 11 writes `JSON_CONTAINS`, chosen by CLR
  nullability, refused for six types and blind to a null ([KB-086](knowledge/KB-086-ef-core-11-writes-json-contains-which-sql-server-2025-refuses-for-dates-guids-and-floats.md),
  [KB-087](knowledge/KB-087-ef-core-11-s-json-contains-finds-no-null.md)). Over value objects the `net11.0` asset
  rewrites it to `Where(e => e == x).Any()`, in a query and in a query filter, and refuses it over `List<OrderId?>`;
  `SqlServer2025ContainsTests` runs every kind on SQL Server 2025.
- **A member of a complex type as the key (EF Core 11).** `HasKey(e => e.Identity.Id)` over a value object is
  generated as the wrapped type's key there is, on the three providers (`KeyShapes`' `ComplexTypeMember`;
  [KB-077](knowledge/KB-077-ef-core-11-maps-what-a-key-path-goes-through-as-a-complex-type.md)). The convention of
  decision 132 goes over the properties of an entity's keys for it, not the entity's declared properties: a complex
  type's member is none of those, and a key over `ulong` there threw at `Add` (issue 303).
- **Keys over an integer are generated on add (decided 2026-09-28, [decision 23](adr/0023-value-object-key-over-integer-generated.md)).** EF's value
  generation convention reads the property's CLR type, so a value-object key was never generated: an
  entity added without one was stored as 0, and switching an `int` key to a value object dropped its
  identity column. A convention plugin marks a single-column, non-foreign key over the integer types
  EF generates (`int`, `long`, `short`, `sbyte` and the unsigned ones, as EF's `IsInteger()` minus
  `byte` and `char`) as generated on add, at convention precedence. It runs after the last
  hierarchy-mapping and shared-table convention: SQLite re-decides a key from its CLR type when the
  root's mapping strategy is set, which reset a TPH root's key to not generated, and a TPC key stays
  generated only where the provider gave it a sequence, as for a plain `int`
  ([decision 58](adr/0058-integer-key-follows-ef-rule.md)). The sequence is read in the first table
  the key is mapped to, as the providers' own conventions read it: an abstract TPC root has no table
  of its own, and reading the root's table took the generation away (2.0.0's review: on PostgreSQL
  every entity was stored with 0). The model tests build each shape for SQLite, Npgsql and SQL
  Server, an abstract TPC root included. Where the provider has no identity for the type, a plain key
  is not generated either, and neither is the value object's (measured on PostgreSQL 18: a `ulong` is
  `numeric(20,0)`, strategy none). From a 1.5.1 snapshot, the `AlterColumn` that declares a key
  generated adds the identity to a key over `sbyte`, `ushort` or `uint` on PostgreSQL; SQL Server's
  migrations generator refuses it for those and `ulong` ("To change the IDENTITY property of a column,
  the column needs to be dropped and recreated"), as for any key whose identity changes. A key over a
  `Guid` is left alone: the application assigns `OrderId.New()`, and a generated key that is already
  set makes EF take a new entity reached through a navigation for an existing one.
  - **Declared generated is not parity (decided 2026-10-13, [decision 63](adr/0063-char-keys-application-assigned-ulong-documented.md)).**
    The convention declares a key generated (`ValueGenerated`); the provider supplies the mechanism,
    and EF picks the generator that fills a key at `Add` by its CLR type, else by its converter's
    provider type, which for a value object is the column's. Where the provider stores the wrapped
    type through a converter of its own, a value object's default key therefore gets another
    generator than a plain key. Two consequences, measured on all three providers' models and `Add`,
    and on PostgreSQL 18's inserts:
    - **A key over `char` is never declared generated.** No provider generates one: PostgreSQL refuses
      an identity on `character(1)` (22023, at creation and in the `AlterColumn` from a 1.5.1
      snapshot), SQLite refuses the `TEXT … AUTOINCREMENT` column of a plain key, and a plain key on
      SQL Server (`nvarchar(1)`, no identity) reaches the insert with only a temporary value, which EF
      leaves out (read from the model; no SQL Server here). On SQL Server the value object's key, declared generated, got a permanent
      character of a GUID string at `Add`, which was stored. It is `Never`, as in 1.5.1; an explicit
      `ValueGeneratedOnAdd()` or value generator still applies. A default `'\0'` is stored as it is.
    - **A default key over `ulong` threw `OverflowException` at `Add`** on SQL Server and PostgreSQL,
      whose column is a `decimal`: EF's temporary `decimal` is negative. Since 2.3.0 ([decision 114](adr/0114-a-value-object-s-temporary-number-is-its-wrapped-type-s.md))
      a value object over a number gets the temporary values of its wrapped type, from a factory in its
      converter's mapping hints, which EF consults after a generator on the property and after HiLo
      ([KB-047](knowledge/KB-047-a-converter-s-hints-factory-comes-after-hilo.md)). The same reaches a `char`
      key configured on add, which got a character of a GUID string on SQL Server. `--nativeaot` writes the
      mappings out as code without the factory, so there a default `ulong` key still throws, and a test pins it.
    - **On EF Core 11 that factory is on the property ([decision 132](adr/0132-on-ef-core-11-a-ulong-or-char-key-s-temporary-value-is-a-factory-on-the-property.md)).**
      EF Core 11 removed the factory of a converter's hints, so the `net11.0` asset gives a key over `ulong` or `char`
      that EF generates on add `WrappedTypeValueGeneratorFactory`, as a key over a `Guid` or a `string` has it on both
      assets. A factory on the property comes before SQL Server's HiLo, which then is not chosen for a `ulong` key
      until the application clears the factory, and it reaches a `--nativeaot` compiled model and a converter named
      by hand, which the hints did not.
    - **A factory only where EF generates the wrapped type's property (#288).** EF generates a value at `Add` for a
      generated key, or for any property with a factory. So the convention sets the factory only for a property
      that is generated on add and part of a key, by EF's own rule for a foreign key; a value object declared
      generated that is no key (a column a trigger or `ValueGeneratedOnUpdate()` fills) is left as the plain
      property is. From 2.2.0 to 2.3.1 such a `Guid` or `string` was stored with a generated Guid.
- **Conventions for the wrapped type do not reach a value object.** `ConfigureConventions`
  (`Properties<decimal>()`) matches the property's CLR type; the README says to configure the value
  object (`Properties<Amount>()`). Measured 2026-09-28 for precision, maximum length, column type and
  an enum conversion.
- **Stored JSON (decided 2026-09-27).** The generated JSON converter applies `Create` ([Aspects](aspects.md)), which
  is right for input and wrong for JSON the application stored itself (an event store, a document
  column): a rule added later would make old documents unreadable. `StoredJsonConverterFactory`, in
  the base package because it is a System.Text.Json concern, is the opt-in for such a store's
  `JsonSerializerOptions`. It hands out the generated converter in a mode only it can create
  (a private constructor), so stored documents are read in exactly the format they were written
  in, dictionary keys included. SECURITY.md lists it beside the EF satellite as the two
  validation-free paths.
- **How far the translation is unique, measured 2026-09-27**
  ([spikes/ValueTranslation](../spikes/ValueTranslation/README.md)):
  - `.Value` in a query predicate fails in Vogen 8.0.7 and in plain EF Core 10. Thinktecture
    10.5.0 has no public `.Value`.
  - Querying the underlying value through a **conversion-operator cast** works in plain EF Core
    10, and that is how Thinktecture users get it.
  - README claim: "`.Value` works in LINQ as it does in memory". Never "the only library that can
    query by the underlying value".
