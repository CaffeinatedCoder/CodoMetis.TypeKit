---
verified: 2026-12-01
pins:
  - external Roslyn 5.9.0
  - external Roslyn 5.12.0
  - sdk 11.0.1xx
source: spikes/UnionSymbols, run 2026-12-01 with Microsoft.CodeAnalysis.CSharp 5.0.0, 5.9.0 and 5.12.0 (the compiler of SDK 11.0.100, Roslyn/bincore/Microsoft.CodeAnalysis.CSharp.dll 5.1200.26.53018) over the same C# 15 source, read from source and from its emitted image; the 5.12.0 package's Microsoft.CodeAnalysis.xml, which documents ITypeSymbol.IsUnion, UnionCaseTypes and IsClosed
turned-on: issue 209 and decision 142 (CMTK0010 asks the compiler for [UnionType] and [ClosedHierarchy], the attributes only where it has no answer)
test: test/CodoMetis.TypeKit.Facts/KB080.cs
---

# KB-080. Roslyn says a type is a C# 15 union or a closed class through `ITypeSymbol.IsUnion` and `IsClosed`, and shows neither attribute where it made it

| | 5.0.0 | 5.9.0 | 5.12.0 |
|---|---|---|---|
| `ITypeSymbol.IsUnion`, `IsClosed` | absent | public, `[Experimental("RSEXPERIMENTAL006")]` | public |
| `ITypeSymbol.UnionCaseTypes` | absent | absent | public |
| compiles `union` and `closed` | no | at `LanguageVersion.Preview` | at `LanguageVersion.Preview` |

What 5.9.0 and 5.12.0 answer alike, for a type in source and the same type read from its emitted image:

| The type | `IsUnion` | `IsClosed` | `GetAttributes()` in source | from metadata |
|---|---|---|---|---|
| `union Pet(Cat, Dog)` | true | false | no `[Union]` | `[Union]` |
| `[Union] struct Written : IUnion`, the attribute form | true | false | `[Union]` | `[Union]` |
| `[Union] class OpenWritten : IUnion`, not sealed | true | false | `[Union]` | `[Union]` |
| `struct OnlyInterface : IUnion`, no `[Union]` | false | false | | |
| `Pet?` | false | false | | |
| `closed class Shape`, `closed record Animal` | false | true | no `[IsClosedType]` | no `[IsClosedType]` |
| `sealed class Circle : Shape` | false | false | | |

- **The rest of the symbol API reads the declaration.** A union declared with `union` is a sealed struct, not readonly
  (`readonly union` is) and not a record, implementing `IUnion`, with a public constructor per case and a parameterless
  one, and a `<Value>k__BackingField`. A closed class or record is abstract and not sealed.
- **A compiler without the properties reads the attributes from metadata.** 5.0.0, given the image 5.12.0 emitted,
  shows `[Union]` on every union and `[IsClosedType]` on every closed class, and refuses to derive from a closed class
  (CS9041, "requires compiler feature 'ClosedClasses'").

So the compiler's answer is the property: the attributes are there only where the type was emitted, and for a closed
class not even there.

Not measured: Metalama's compiler, which the smoke test's `net11` consumer builds; compilers between 5.0.0 and 5.9.0.
