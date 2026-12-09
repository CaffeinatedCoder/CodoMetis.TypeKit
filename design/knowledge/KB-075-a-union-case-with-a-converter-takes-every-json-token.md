---
verified: 2026-12-09
pins:
  - sdk 11.0.1xx
  - external System.Text.Json 11.0.1
source: measured on the .NET 11.0.0 runtime with unions declared in C# 15 over a plain struct with a JsonConverter<T> of its own, under DefaultJsonTypeInfoResolver; the source generator's SYSLIB1227 for the same union in a JsonSerializerContext, built by SDK 11.0.100; https://learn.microsoft.com/dotnet/standard/serialization/system-text-json/union-types (updated 2026-09-29), which says a case is chosen by JSON token type and that a payload with zero or several candidates throws JsonException; re-read 2026-12-09 at the 11.0.1 servicing release, on runtime 11.0.1 with SDK 11.0.101, by test/CodoMetis.TypeKit.Facts/KB075.cs, which holds unchanged
turned-on: issue 213 (Option, Result and a value object as a union case, held by UnionRefusalTests, UnionUnreadableInputTests and UnionCaseTests) and issue 272's question whether the classifier sees a value object's converter as its wrapped type's token
test: test/CodoMetis.TypeKit.Facts/KB075.cs
---

# KB-075. System.Text.Json gives a union case with a converter of its own every JSON token, so another case's token is ambiguous

.NET 11's serializer writes a C# 15 union as its active case, with no wrapper, through that case's contract, and a
union with no case (`default`) as `null`. It reads by the JSON token: each case takes the tokens its contract writes,
and the document goes to the one case that takes its token.

A case whose type has a converter of its own, by `[JsonConverter]` or from the options, may write anything, so it
takes every token:

| `union TextOrNumber(Text, int)`, `Text` with a converter that writes a string | |
|---|---|
| write the `Text` case | `"a"`, by the converter |
| read `"a"` | the `Text` case: no other case takes a string |
| read `5` | `JsonException`, "JSON value type 'Number' is ambiguous for union type '…' because multiple case types can use this value type. Specify a custom type classifier to support deserialization." |
| read `true` | the converter is asked, and refuses in its own words |
| read `null` | the union with no case |

The same union over `string` and `int` reads both tokens, and refuses `true` itself ("JSON token type 'True' is not
supported for union type"). The serializer's own refusals name the token's kind and the union, never the document's
text.

The source generator says the same at build time: SYSLIB1227, a warning, "case types 'Text', 'int' all serialize as
JSON value type 'Number'", for every union with such a case beside another, and asks for
`JsonUnionAttribute.TypeClassifier`.

So for TypeKit: an `Option` or a `Result` in a union is reached, and refuses, for every write and for every token no
other case takes; and a union over a value object reads the value object's own token and no other case's, where the
same union over the wrapped type reads both. A classifier of the application's own is the way to read both.

Not measured: a classifier (`JsonUnionTypeStructuralClassifier`, `JsonSerializerOptions.TypeClassifiers`), a nullable
case, and a union as a dictionary key.
