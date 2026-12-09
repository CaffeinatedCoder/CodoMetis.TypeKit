---
verified: 2026-12-09
pins:
  - sdk 11.0.1xx
  - external System.Text.Json 11.0.1
source: measured 2026-12-03 on the .NET 11.0.0 runtime with SDK 11.0.100, unions declared in C# 15 over a struct with a JsonConverter<T> of its own, under DefaultJsonTypeInfoResolver and a JsonSerializerContext (test/CodoMetis.TypeKit.Facts/KB091.cs); the source of JsonUnionTypeStructuralClassifier at the tag v11.0.0 (https://github.com/dotnet/runtime/blob/v11.0.0/src/libraries/System.Text.Json/src/System/Text/Json/Serialization/JsonUnionTypeStructuralClassifier.cs), which reads a case's tokens from the internal JsonConverter.GetSupportedJsonValueTypes; the public surface of System.Text.Json 11.0.0 read by reflection; re-read 2026-12-09 at the 11.0.1 servicing release, on runtime 11.0.1 with SDK 11.0.101, by test/CodoMetis.TypeKit.Facts/KB091.cs, which holds unchanged
turned-on: issue 322 and decision 151 (how ValueObjectUnionClassifier knows which tokens a case takes)
test: test/CodoMetis.TypeKit.Facts/KB091.cs
---

# KB-091. A classifier in the options is asked for every union, and a case's JSON Schema names the tokens the serializer gives it

[KB-079](KB-079-a-union-classifier-of-the-application-s-own-reads-every-case.md) measured a classifier a union names.
This is the rest of its "not measured" list, and how a classifier can know a case's tokens.

**A factory in `JsonSerializerOptions.TypeClassifiers` is asked for every union the options read**, once per union,
under reflection and under a source-generated context alike. `CanClassify` gets the union's type and its cases, in
their order; where it answers `false` the union is read as without it, and `JsonTypeInfo.TypeClassifier` stays null.
One factory reads several unions, and a union inside an object or an array.

**A union's own `[JsonUnion(TypeClassifier = …)]` comes first.** The options' factory is then not asked for that
union at all.

**A nullable case is the `Nullable<T>` type.** `JsonUnionCaseInfo.CaseType` is `Nullable<Text>` with `IsNullable`
true, and that type is what the classifier answers for it.

**A null is the union with no case before any classifier runs.** A token the classifier answers `null` for is
refused: `JsonException`, "The custom type classifier for union type '…' returned null for JSON token type 'True'",
without the document's text.

**The serializer reads a case's tokens from its converter, by an internal member.**
`JsonConverter.GetSupportedJsonValueTypes(JsonNumberHandling)` is overridden by the built-in converters and answers
every token for any other. Nothing public reads it, and `JsonTypeClassifierContext.DeclaringTypeInfo` is internal
too, so a classifier of the application's cannot ask the serializer what a type takes.

**The schema exporter names the same tokens.** `options.GetJsonSchemaAsNode(type)`:

| Type | Default | `AllowReadingFromString` (and `JsonSerializerDefaults.Web`) |
|---|---|---|
| `int`, `Int128` | `{"type":"integer"}` | `{"type":["string","integer"],"pattern":…}` |
| an enum | `{"type":"integer"}` | the same |
| `double`, `decimal`, `Half` | `{"type":"number"}` | `{"type":["string","number"],"pattern":…}` |
| `Guid`, `DateTime`, `DateOnly`, `TimeSpan`, `char`, `byte[]`, `Uri`, `Version`, `string` | `{"type":"string",…}` | the same |
| `bool` | `{"type":"boolean"}` | the same |
| a class with properties, a dictionary | `{"type":"object",…}` | the same |
| an array | `{"type":"array",…}` | the same |
| an enum under `JsonStringEnumConverter` | `{"enum":["Red","Green"]}`, no `type` | the same |
| `JsonElement`, `object`, a type with a converter of the application's | `true` | the same |
| a union | `{"anyOf":[…]}`, a branch per case | |

And the serializer agrees: under `AllowReadingFromString`, `union(string, int)` refuses `"5"` as ambiguous, where
under the defaults it is the string.

**One difference: a named floating-point literal.** Under `AllowNamedFloatingPointLiterals` the schema of a `double`
is `{"anyOf":[{"type":"number"},{"enum":["NaN","Infinity","-Infinity"]}]}`, and the serializer gives the `double` the
number alone: `union(double, string)` reads `"NaN"` as the string case, though it writes `double.NaN` as `"NaN"`.

Not measured: a union-level `[JsonNumberHandling]`, a classifier that reads ahead in the reader, and
`JsonUnionTypeStructuralClassifier` beside another factory.
