# Spike: how does Roslyn tell a C# 15 union and a closed class apart, without names?

**Status: run 2026-12-01, answered.** Issue #209, for `[UnionType]` and `[ClosedHierarchy]` under CMTK0010
([decision 142](../../design/adr/0142-union-type-and-closed-hierarchy-ask-the-compiler.md)).

**Question.** The analyzers reference Microsoft.CodeAnalysis 5.0.0, which compiles C# 14. Discovery is never by name.
The issue proposed resolving `System.Runtime.CompilerServices.UnionAttribute`, `IUnion` and the closed-class marker as
symbols from the compilation. Does a C# 15 compiler show them where an analyzer looks, and what else can it ask?

**Answer: ask the compiler.** `ITypeSymbol.IsUnion` and `ITypeSymbol.IsClosed` answer for every union and closed
class, in source and from metadata, and are public in 5.9.0 (experimental there, `RSEXPERIMENTAL006`) and 5.12.0, the
SDK 11.0.100's compiler. The attributes are not where an analyzer looks: a union declared with `union` shows no
`[Union]` in source, and a closed class shows no `[IsClosedType]` in source or from metadata. Only a compiler without
the properties (5.0.0) shows both attributes, from metadata. KB-080 and KB-081 hold the facts.

## The probe

`Probe/` compiles one C# 15 library with the Roslyn its `RoslynVersion` names, against .NET 11's reference assemblies
(`packs/Microsoft.NETCore.App.Ref/11.0.0`), and prints for each type what the symbol API says, from source and from the
emitted image: kind, sealed, abstract, record, readonly, `IsUnion` and `IsClosed` (read by reflection, so every version
runs), the union and closed attributes in `GetAttributes()`, interfaces and public constructors. It also derives from a
closed class in a second compilation, and writes edge shapes: a `[Union] class` not sealed, a `readonly union`, `Pet?`,
`[IsClosedType]` by hand. To repeat:

```bash
dotnet run --project spikes/UnionSymbols/Probe                                # 5.12.0, the SDK 11.0.100's compiler
dotnet run --project spikes/UnionSymbols/Probe -p:RoslynVersion=5.9.0         # the version the net11.0 tests pin
dotnet run --project spikes/UnionSymbols/Probe -p:RoslynVersion=5.0.0 -- spikes/UnionSymbols/Probe/bin/Debug/net10.0/Lib.dll
```

The last reads, with 5.0.0, the library the first run emitted (`Lib.dll` beside the probe), since 5.0.0 compiles no
union.

## Findings

| | 5.0.0 | 5.9.0 | 5.12.0 |
|---|---|---|---|
| `ITypeSymbol.IsUnion`, `IsClosed` | absent | public, `[Experimental("RSEXPERIMENTAL006")]` | public |
| `ITypeSymbol.UnionCaseTypes` | absent | absent | public |
| `union`, `closed` in source | parse errors | compiled at `Preview` | compiled at `Preview` |

| Type | `IsUnion` | `IsClosed` | attributes, source | attributes, metadata (5.9, 5.12) | metadata, 5.0.0 |
|---|---|---|---|---|---|
| `union Pet(Cat, Dog)` | true | false | none | `[Union]` | `[Union]` |
| `[Union] struct CustomStruct : IUnion` | true | false | `[Union]` | `[Union]` | `[Union]` |
| `[Union] sealed class CustomClass : IUnion` | true | false | `[Union]` | `[Union]` | `[Union]` |
| `[Union] class OpenUnion : IUnion`, not sealed | true | false | `[Union]` | | |
| `struct OnlyInterface : IUnion` | false | false | none | none | none |
| `Pet?` | false | false | | | |
| `closed class Shape`, `closed record Animal` | false | true | none | none | `[IsClosedType]` |
| `sealed class Circle : Shape` | false | false | none | none | none |

- A union declared with `union` is a sealed struct, not readonly (a `readonly union` is), not a record, implementing
  `IUnion`, with a constructor per case and a parameterless one, and `<Value>k__BackingField`.
- A closed class or record is abstract and not sealed. Another assembly deriving from it fails with CS9382 (5.9.0,
  5.12.0) and CS9041, "requires compiler feature 'ClosedClasses'" (5.0.0). `[IsClosedType]` written by hand fails with
  CS8335 in C# 15.

So the analyzer reads `IsUnion` and `IsClosed` from the running compiler's `ITypeSymbol` by reflection
(`CompilerKinds`), and the attributes only where the compiler has neither property.
