---
verified: 2026-12-09
pins:
  - sdk 11.0.1xx
  - external System.Text.Json 11.0.1
source: dotnet/runtime at v11.0.0, src/libraries/System.Text.Json/src/System/Text/Json/Serialization/Metadata/DefaultJsonTypeInfoResolver.Union.cs, PopulateUnionCases ("paramType.GetCustomAttribute<CompilerGeneratedAttribute>() is not null" skips the constructor); measured on the .NET 11.0.0 runtime with two record structs that differ in the attribute alone, under DefaultJsonTypeInfoResolver and under a JsonSerializerContext; re-read 2026-12-09 at the 11.0.1 servicing release, on runtime 11.0.1 with SDK 11.0.101, by test/CodoMetis.TypeKit.Facts/KB071.cs, which holds unchanged
turned-on: issue 296, where the generators marked a value object's own type [CompilerGenerated], so it was no case of a union under reflection (UnionCaseTests, GeneratedMemberAttributeTests)
test: test/CodoMetis.TypeKit.Facts/KB071.cs
---

# KB-071. System.Text.Json's reflection resolver leaves a `[CompilerGenerated]` type out of a union's cases

Under reflection, a union's cases are the parameter types of its public constructors with one parameter, in
declaration order, and a parameter type that carries `[CompilerGenerated]` is skipped. `JsonTypeInfo.UnionCases`
then lists the other cases alone:

| `union MarkedOrNumber(Marked, int)`, `Marked` a record struct with `[CompilerGenerated]` | reflection | a source-generated context |
|---|---|---|
| `UnionCases` | `int` | `Marked`, `int` |
| write the `Marked` case | `JsonException`, "The runtime type '…Marked' is not supported by union type '…'." | `{"Text":"a"}` |
| read `{"Text":"a"}` | `JsonException`, "JSON token type 'StartObject' is not supported for union type '…'." | the `Marked` case |

The same struct without the attribute is a case under both. A union whose every case is skipped has none, and each
write and read throws `InvalidOperationException`, "The union type '…' must specify at least one union case."

So a type its author wrote must not carry the attribute, whatever a generator adds to its members.

Not measured: why the resolver skips it (the source has no comment there), and other serializers.
