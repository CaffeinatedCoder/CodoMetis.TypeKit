# What a consumer varies

The claims say what is promised, and the surface says what is offered. Neither says which settings a consumer
combines: the JSON options of the host, the OpenAPI version, MVC or a minimal API, the EF provider, the shape of
their own type. This is the hand-written list (design/adr/0112): one section per surface family, each axis with
its values, the tests that already vary it, and the pairs no test varies yet, which are the next probe class.

A **probe class** (`*ProbeTests`) is an ordinary test over the full product of a few axes, in the project that
already has the harness. Its oracle is the document's promise, it ends in `Candidates.Verdict`, and it is
registered in `oracles.json` with a seed like every other oracle. It stays under a minute: nothing replays it by
footprint, it runs with the suite.

## The oracles this repository promises

- **JSON parity (differential).** A shape with a value object and the same shape with the wrapped type serialize
  to the same bytes, as a value, a property and a dictionary key. `JsonParityTests`.
- **Schema parity (differential).** The OpenAPI schema of a value-object property equals the wrapped type's, with
  value objects as components and inlined (`InlineValueObjects`). `SchemaTests`, `NullablePositionTests`.
- **Column parity (differential).** The EF model gives a value-object property the wrapped type's column, and a
  key the wrapped type's generation. `MappingTests`, `KeyGenerationVariantTests`, `ColumnFacetVariantTests`.
- **One set of rules (differential).** `TryFrom`, `Parse`, the JSON converter, the type converter and the
  binders refuse what `Create` refuses. `EntryPointValidationTests`.
- **Arithmetic parity (differential).** A value object's generated arithmetic operator gives what the wrapped
  type's own gives, value or exception, unchecked and checked, for every numeric wrapped type and both record
  shapes. `ArithmeticParityTests`.
- **Arithmetic in a query (differential).** A value object's generated operator in an EF Core query keeps the rows,
  and reads the values, the same operator keeps in memory, on SQLite, PostgreSQL and SQL Server. `ArithmeticQueryTests`.
- **No refusal quotes the input (exception).** A sentinel in refused input never reaches a message.
  `UnreadableInputTests`.
- **Off the wire (exception).** `Option` and `Result` refuse System.Text.Json in both directions, as a case of a
  C# 15 union too. `NotWireTypeTests`, `UnionRefusalTests`.
- **Every member, by reflection (completeness).** A null delegate on every branch, an uninitialized result, the
  context an asynchronous callback runs on. `NullDelegateTests`, `UninitializedResultTests`, `AsynchronousContextTests`.

## The axes

| Family | Axis | Values | Varied by | Pairs no test varies yet |
|---|---|---|---|---|
| JSON | the host's options | defaults, Web, a naming policy, a dictionary-key policy, number handling, a host converter; on `net11.0` System.Text.Json 11's naming policy on a type and a member's over it, an ignore condition on a type (when writing default, when writing null) and type classifiers, each under reflection and a source-generated context, as a property, a list element and a dictionary key | `JsonParityTests` | reference preservation beside a dictionary key; a value object as a union case under a classifier of the application's |
| JSON | an ignore condition | `WhenWritingDefault` set by the options, the property's attribute and on `net11.0` the type's, each with and without `ValueObjectJsonModifiers.WhenWritingDefault`, a struct and a class value object over each wrapped kind at its default and at a value, under reflection and a source-generated context | `ValueObjectJsonModifierTests` | an inherited property under a base type's attribute; `WhenWritingNull` beside a class value object |
| JSON | the wrapped type | every built-in the generators wrap, nullable or not; on `net11.0` `Decimal32`, `Decimal64`, `Decimal128` and `BFloat16`, NaN and an infinity among the values | `JsonParityTests`, `JsonTests` | a nullable value object over a `net11.0` number type |
| JSON | a C# 15 union on `net11.0`, declared without the Generators package | the case (`Option`, both results, a fault, a marker; a value object of each shape, a closed set, a fault set), the other case's token, the resolver (reflection, a source-generated context), a closed hierarchy with `InferClosedTypePolymorphism` | `UnionRefusalTests`, `UnionCaseTests`, `UnionUnreadableInputTests` (`test/CodoMetis.TypeKit.Unions.Tests`) | a union declared in a woven project (#272); a classifier of the application's own, which is what reads another case's token beside a value object (KB-075); a nullable case; a union as a dictionary key or value |
| OpenAPI | the version | 3.2 on `net11.0` (ASP.NET Core 11's default), 3.1, 3.0, 2.0: `OpenApiVersions` (`test/CodoMetis.TypeKit.AspNetCore.Tests/Variants/`) | every test over the versions, and on `net11.0` every test that names none; `DocumentVersionTests` holds the axis to the document | a withheld fault name under 2.0; OpenAPI 3.2's `query` operation |
| OpenAPI | a server-sent events response | the payload (a value object of each wrapped family, a nullable, a list, a shape, a closed set), the version, components or inlined | `ServerSentEventsTests` | a plain `IAsyncEnumerable<T>` with an event type; a union payload (#272); MVC |
| OpenAPI | what an endpoint declares for a status its fault answers | one problem (the form, the media type, the problem type), and several types: a problem and a type in both orders, two problems, a problem beside text, under one media type or two | `FaultResponseTests` | more than two types; `Results<…>` types that share a status |
| OpenAPI | where value objects are described | components, inlined by `InlineValueObjects`, everything inlined by the host | `SchemaTests`, `NullablePositionTests`, `DescribedParameterTests`, `PatchSchemaTests` | `InlineValueObjects` beside a described type's parameter (`DescribedParameterTests` inlines by the host's own delegate) |
| HTTP | the host | minimal API, MVC with `[ApiController]`, MVC without | `MvcBindingTests`, `FaultStatusScopeTests` | |
| EF | the provider | SQLite, Npgsql, SQL Server | `KeyGenerationVariantTests`, `QueryTranslationVariantTests` | |
| EF | where a key sits | `KeyShapes` (`test/CodoMetis.TypeKit.EntityFrameworkCore.Tests/Variants/`), on `net11.0` a member of a complex type too | `KeyGenerationVariantTests`, `SqlServerKeyVariantTests` | a foreign key to a key inside a complex type; a key inside a JSON-mapped complex type |
| EF | a collection of value objects | the collection (a list, an array; a complex and an owned collection as JSON), how it is configured (the convention, `PrimitiveCollection`, `Property`), the element's kind (`WrappedKinds.Queries`), the provider | `CollectionVariantTests` | a query over the elements per configuration (`QueryShapes` has the primitive collection by convention); a nullable element; a collection inside a complex type |
| EF | the query | `QueryShapes` | `QueryTranslationVariantTests` | |
| Analyzers | where a type argument is written, and what it is | `TypeArgumentSites`, `TypeArgumentKinds` (`test/CodoMetis.TypeKit.Analyzers.Tests/Variants/`) | `TypeArgumentConstraintVariantTests` | |
| Generation | the declaration's shape | record struct, record class, struct, class; sealed or not; over each wrapped kind, the number types .NET 11 adds among them (`Net11NumberTypeTests`); on `net11.0` at C# 15 a union (declared, partial, the attribute form) or a `closed` class declaring a marker or a closed set, and a value object over a union (of classes, of a number and a text, plain, record class, validated) or a `closed` class (with and without `InferClosedTypePolymorphism`), a closed set over a `closed` base | `BuildOutcomeTests`, `GeneratedSurfaceTests`, `UnionAndClosedBuildTests`, `UnionWrappingTests` | a union with a `Parse` or a type converter of its own; a union as a dictionary key of a value object; a value object over a union in an EF Core column |
| EF | an operator in a query | the operator, the other operand (the value object, the wrapped type as a literal, a parameter or a column), the result (the value object or the wrapped type), the site (a column, a nullable column, a JSON property, a navigation, a query filter, named or not), the use (a filter, a projection, an ordering, an aggregate, `.Value` of it), who stores the column (TypeKit's converter, the application's own), generated or written by hand; on SQLite, PostgreSQL and SQL Server | `ArithmeticQueryTests`, `ArithmeticQueryFilterTests`, `ForeignConvertedArithmeticTests`, `HandWrittenArithmeticTests` | an operator over a primitive collection's element; a `GroupBy` key |
| Generation | a format or a parse the wrapped type's runtime changes | `"X"` and `"x"` with a precision or none on `double`, `float` and `Half` (a hex float on `net11.0`, `FormatException` on `net10.0`), under a null provider, the invariant culture and a comma culture, through `ToString` and both `TryFormat`s; a hex float parsed with the default styles, over a string, a span, UTF-8 and the type converter | `HexFloatFormatTests` | `TryParsePartial`, which a value object does not offer (decision 145) |
| Generation | the operator interfaces a plain value object declares | each arithmetic interface, the other operand and the result as the value object or another type, declared directly or through another interface, written by hand (public, explicit, a base record's explicit, an interface's explicit) or not; over every numeric wrapped type and both record shapes | `ArithmeticParityTests`, `ArithmeticTests`, `ArithmeticBuildTests` | an operator interface beside a hand-written `CompareTo` |

An empty last column means nobody has looked yet, not that nothing is missing. Fill it when a feature lands or a
finding names a combination no test varied.
