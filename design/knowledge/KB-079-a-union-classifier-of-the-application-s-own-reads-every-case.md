---
verified: 2026-12-09
pins:
  - sdk 11.0.1xx
  - external System.Text.Json 11.0.1
source: measured on the .NET 11.0.0 runtime with a JsonTypeClassifierFactory named by [JsonUnion(TypeClassifier = ...)] on a C# 15 union of a struct with a converter of its own and an int, under DefaultJsonTypeInfoResolver and a JsonSerializerContext built by SDK 11.0.100; the same over value objects in a project Metalama 2027.0 weaves (UnionJsonTests); the public surface of System.Text.Json 11.0.0 read by reflection (JsonTypeClassifier, JsonTypeClassifierFactory, JsonTypeClassifierContext, JsonUnionAttribute, JsonSerializerOptions.TypeClassifiers, JsonTypeInfo.TypeClassifier); re-read 2026-12-09 at the 11.0.1 servicing release, on runtime 11.0.1 with SDK 11.0.101, by test/CodoMetis.TypeKit.Facts/KB079.cs, which holds unchanged
turned-on: issue 272's question whether TypeKit says which token a value object writes (decision 140), and issue 322
test: test/CodoMetis.TypeKit.Facts/KB079.cs
---

# KB-079. A union classifier of the application's own reads every case, a case with a converter included

.NET 11's serializer reads a union by token, and a case with a converter of its own takes every token, so another
case's token is ambiguous (KB-075). A classifier settles it. It is a delegate,
`Type? JsonTypeClassifier(ref Utf8JsonReader reader)`, made by a `JsonTypeClassifierFactory`, whose
`CanClassify(JsonTypeClassifierContext)` sees the union's type and its cases (`DeclaringType`, `UnionCases`) and whose
`CreateJsonClassifier(context, options)` returns the delegate. A union names one with
`[JsonUnion(TypeClassifier = typeof(Factory))]`; `JsonSerializerOptions.TypeClassifiers` holds factories for every
union of the options, and `JsonTypeInfo.TypeClassifier` sets one in a contract.

| `[JsonUnion(TypeClassifier = …)] union(Text, int)`, `Text` with a converter | reflection | source-generated context |
|---|---|---|
| read `"a"` | the `Text` case | the `Text` case |
| read `5` | the `int` case | the `int` case |
| a token the classifier answers `null` for | `JsonException`, "The custom type classifier for union type '…' returned …", without the document's text | the same |
| SYSLIB1227 at build time | | not reported |

The same holds over value objects declared beside the union in a project the generators weave: `union(OrderId, int)`
reads both tokens with such a classifier, under both resolvers, where without it `5` is ambiguous.

So for TypeKit: a classifier is the way to read a union over value objects as the same union over the wrapped types
reads. The application can write one per union today; TypeKit knows what each value object wraps and could provide it
(issue 322).

Not measured here: a classifier that reads ahead (the reader is passed by reference). `TypeClassifiers` on the
options and a factory that answers several unions are
[KB-091](KB-091-a-classifier-in-the-options-is-asked-for-every-union-and-a-case-s-schema-names-its-tokens.md), and the
ASP.NET Core options carry one through `ConfigureHttpJsonOptions` (`UnionRequestTests`). TypeKit provides the
classifier since issue 322 (decision 151).
