# 0139. A value object wraps a C# 15 union or a closed class, and neither is a value object itself

Date: 2026-12-01
Status: accepted

Context: 2026-12-01, issue #223; [aspects](../aspects.md), [closed sets](../closed-sets.md). Metalama 2027.0 compiles a
woven project at C# 15 on `net11.0` ([decision 129](0129-metalama-2027-0-moves-into-2-4-0.md)), so a consumer can now
declare a union or a `closed` class beside value objects, and nothing defined what the generators do with either.
Measured 2026-12-01 on SDK 11.0.100 and Metalama 2027.0.9-preview, in a `net11.0` consumer at C# 15:

| Declaration | Before |
|---|---|
| `union UnionVo(int, string) : IValue<int>`, partial or not | CMTK1000 to CMTK1002 (partial, record, readonly), then LAMA0555 introducing the field into a union, and LAMA0041 |
| `closed partial record ClosedVo : IValue<string>` | CMTK1022, "'ClosedVo' is abstract", with no word of `closed` |
| `closed partial class ClosedSet : IClosedSet<ClosedSet>` | CMTK1014, "a set with subtypes is not closed" |
| `union ... : IClosedSet<...>` | CS0452, the interface's `class` constraint: C#'s own error |
| `readonly partial record struct PetId : IValue<Pet>`, `Pet` a union | generated; JSON the union's, byte for byte; equality by the union's `ValueType.Equals` |
| the same over `union NumberOrText(int, string)` | `IParsable`, through the union's constructor of a `string`: `Parse("5")` was the text case, written `"5"` where `From(5)` writes `5` |
| `PetId.From(default(Pet))` | accepted, written as `null`, which `PetId` refuses to read |
| a value object over a `closed` class, a closed set over a `closed` base | generated, as over an abstract class and on an ordinary base |

What C# 15 makes of each (measured by reflection): a union is a sealed struct with `[Union]`, `IUnion`, a public
constructor per case and a public `object? Value`, and it may declare no instance field; a `closed` class is abstract
and carries `[IsClosedType]`. Metalama's documentation warns that `INamedType.IsClosed` may answer `false` in the
preview for the newest Roslyn; on 2027.0.9-preview it answers `true` for the classes above (the refusals below fail
without it, `UnionAndClosedBuildTests`).

## Decision

**A value object may wrap a union or a closed class.** It is the wrapped type on the wire, through `GeneratedJsonPlan<T>`
as any wrapped type, and compares and prints as it does. Two parts of the generated surface change for a union:

- **No parsing through a union's constructor.** A union's constructor of a `string` makes its string case, which is no
  reading of text. A value object over a union gets `Parse` only where the union declares a `Parse` or a type converter
  of its own (`INamedType.IsUnion`, both authoring forms).
- **`From` rejects a union that holds no case** (`value.Value is null`), with the exception it throws for a null. Absence
  is the value object's to say (`PetId?`), as for a nullable wrapped type, and a value object written as `null` could not
  be read back.

A closed class is an abstract class to the serializer: written by its declared members, or with a discriminator where it
carries `[JsonPolymorphic(InferClosedTypePolymorphism = true)]`, and refused on reading where the serializer refuses it.

**A source-generated context lists the union or the closed class beside its value object.** The value object builds
what it wraps from a converter on the options, the type's own `[JsonConverter]` or the serializer's built-in one
(`GeneratedJson.TypeInfo`), and a union or a polymorphic hierarchy has none, so the contract comes from the context.
Measured 2026-12-01 in the smoke test's `aot11` consumer published with Native AOT: with the value objects alone in the
context, each write threw `NotSupportedException`, "JsonTypeInfo metadata for type 'Shop.NumberOrText' was not provided
by TypeInfoResolver of type 'ShopJson'", naming the type to list. That is no silent failure, so it is documented rather
than worked around: the generators cannot add an entry to a context the application's source generator builds.

**A union with a value-object marker is refused as a union** (CMTK1005), before anything else is checked: it has a
`Value` of its own and no place for a field, so no keyword makes it one. **A closed class is refused as closed**: CMTK1022
with a marker, CMTK1014 as a closed set, each message naming the modifier and what to declare instead. No new
diagnostic id: each case already failed the build, and the ids keep their meaning (decision 34 is untouched).

## Consequences

- `UnionAndClosedBuildTests` builds a `net11.0` consumer at C# 15 for the refusals; `UnionWrappingTests` declares the
  wrapped shapes in `CodoMetis.TypeKit.Generators.Tests`, which now compiles at C# 15 on `net11.0`.
- The smoke test's `aot11` consumer publishes a value object over a union and over a closed hierarchy with Native AOT.
- What a union reads when a case is a value object, and the OpenAPI schema of such a union, stay #272's.
