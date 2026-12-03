# 0151. The union classifier reads each case's tokens from its JSON Schema, and matches the serializer where they differ

Date: 2026-12-03
Status: accepted

Context: 2026-12-03, issue #322. [Decision 140](0140-typekit-says-which-json-token-a-value-object-takes-in-a-union.md)
decided that TypeKit says which JSON token a value object takes in a C# 15 union, through a classifier on `net11.0`,
and left how it knows. System.Text.Json 11 decides a case's tokens by an internal member of its converters,
`JsonConverter.GetSupportedJsonValueTypes(JsonNumberHandling)`, which a converter of the application's cannot
override and nothing public reads (the source of `JsonUnionTypeStructuralClassifier` at v11.0.0). So TypeKit cannot
ask the serializer which tokens the wrapped type takes, and a value object's own converter answers "every token".

Measured 2026-12-03 on SDK 11.0.100 and System.Text.Json 11.0.0
([KB-091](../knowledge/KB-091-a-classifier-in-the-options-is-asked-for-every-union-and-a-case-s-schema-names-its-tokens.md)):
a factory in `JsonSerializerOptions.TypeClassifiers` is asked for every union the options read, under reflection and
under a source-generated context, and sees the union's cases; a union's own `[JsonUnion(TypeClassifier = …)]` comes
first; a null is the union with no case before any classifier runs; a token a classifier answers `null` for is the
serializer's `JsonException`, which names the union and the token's kind. The serializer's schema exporter names the
same tokens the serializer gives a type, the number handling included (`["string","integer"]` under
`AllowReadingFromString`), with one difference: under `AllowNamedFloatingPointLiterals` the schema of a `double` lists
`"NaN"`, `"Infinity"` and `"-Infinity"` beside the number, and the serializer gives it the number alone.

## Decision

**`ValueObjectUnionClassifier`, a public `JsonTypeClassifierFactory` in `CodoMetis.TypeKit.ValueObjects`, on the
`net11.0` asset alone.** The application adds it once, `options.TypeClassifiers.Add(new ValueObjectUnionClassifier())`,
or a union names it. `CanClassify` takes a union with at least one case the generators made, a value object or a
closed set, told by `GeneratedValueObjectAttribute` and `GeneratedClosedSetAttribute` and never by `GetInterfaces()`;
every other union stays the serializer's.

**A case's tokens are read from the JSON Schema of what it writes**, the description the base package already has for
OpenAPI ([decision 73](0073-schema-descriptions-follow-the-serializer.md), `JsonSchemaDescription.For`, `DescribedJsonSchema.ExporterOptions`). A value object
under its generated converter is its wrapped type's contract, the one `GeneratedJson.TypeInfo` hands that converter,
so a source-generated context need not list the wrapped type; a closed set is a string; a value object or a wrapped
type whose converter describes itself (`IDescribedJsonConverter`, `JsonSchemaDescriptions`) is what it says, so a
decimal written as a string takes a string; any other case is the schema of its own contract. The schema's `type`
decides, else the values of `enum` or `const`, else its `anyOf` or `oneOf` branches. A schema that says none of
these, the `true` a converter of the application's gets included, takes every token, as without the classifier.

**No table of types.** A table of wrapped types and their tokens would repeat what the serializer knows, miss a
converter the options hold for the wrapped type, and drift with each .NET release. The schema is the serializer's own
word under the application's options, and it is what the OpenAPI document shows for the same case, so reading and the
document agree.

**Where the schema and the serializer differ, the classifier matches the serializer.** The promise is that the union
reads as the same union over the wrapped types reads. In an `anyOf`, a branch that only lists values (`enum` or
`const`, no `type`) beside a branch that names a type adds no token: a `double` under named floating-point literals
takes a number, and `"NaN"` beside a string case is the string's, as `union(double, string)` reads it.
`UnionClassifierTests` holds every row of its catalogue to the control union, so a second difference fails there.

**It answers only what it knows.** A token two cases take, or none, is `null`, and the serializer refuses the
document: "The custom type classifier for union type '…' returned null for JSON token type '…'", without the
document's text. That is another sentence than the serializer's own "is ambiguous", for the same refusal. Two cases
that are both JSON objects are not told apart by their properties; `JsonUnionTypeStructuralClassifier` is the
serializer's for that, and composing with it is not done here.

**Not wired into `AddTypeKit()`.** The ASP.NET Core package registers OpenAPI transformers on the OpenAPI options and
does not touch the HTTP JSON options; the application adds the classifier with `ConfigureHttpJsonOptions`
(`UnionRequestTests`).

Refused:

- **A table of the wrapped types' tokens** (above).
- **Calling `GetSupportedJsonValueTypes` by reflection.** It is internal, trimmed under Native AOT, and free to change.
- **Throwing a `JsonException` of TypeKit's own for a shared token**, to keep the serializer's "ambiguous" wording.
  The classifier's contract is to answer a type or `null`, and the serializer's refusal already quotes no input.
- **A union-level `[JsonNumberHandling]`.** The serializer lets the union's own number handling override a case's.
  The classifier is not given the union's contract (`JsonTypeClassifierContext.DeclaringTypeInfo` is internal), and
  asking the options for it while it is being built is not measured. A union that carries the attribute is read by
  the options' number handling here: a known limit.

## Evidence

- `UnionClassifierTests` (Generators tests, a woven project at C# 15): 13 unions over value objects, each beside the
  same union over the wrapped types, 14 documents, 5 option settings and 2 resolvers, 1820 rows, every one equal to
  its control; without the classifier the same unions refuse more than 15 documents their controls read.
- Seeded 2026-12-03: a value object answered "every token", the behaviour before this decision. 280 rows failed.
- `UnionCaseTests` (a project with no generators): every generated shape beside a `bool`, a plain struct, a validated
  struct, a record class, a closed set and a fault set, under both resolvers.
- `UnionRequestTests`: a minimal API binds each case with the classifier in the HTTP JSON options, and under ASP.NET
  Core's defaults a string beside a number case is a 400 for the union as for its control.
- The consumer smoke test's `aot` consumer on `net11.0`: `union-classified=5 ABC 5 Open`, one union naming the
  classifier and one read through the options, published with Native AOT.

## Consequences

- A new public type on the `net11.0` asset of the base package; the `net10.0` asset is unchanged.
- `docs/json.md` and the base package's README say how to add it and what each case takes.
- KB-079's "not measured" list is answered by KB-091.
