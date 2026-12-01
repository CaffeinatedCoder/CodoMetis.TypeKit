---
verified: 2026-12-01
pins:
  - external Roslyn 5.9.0
  - external Roslyn 5.12.0
  - sdk 11.0.1xx
source: spikes/UnionSymbols, run 2026-12-01 with Microsoft.CodeAnalysis.CSharp 5.9.0 and 5.12.0 (SDK 11.0.100's), a library declaring closed classes and records with sealed subtypes, a second compilation deriving from them through the emitted image, and [IsClosedType] written by hand
turned-on: decision 143 ([Unsealed] takes a closed class until 3.0.0, [ClosedHierarchy] proves [Abstract])
test: test/CodoMetis.TypeKit.Facts/KB081.cs
---

# KB-081. A closed class is abstract, only its own assembly derives from it, and only the compiler marks one

- **Abstract.** `closed class Shape;` and `closed record Animal;` are abstract classes to the symbol API
  (`IsAbstract`), not sealed.
- **Its own assembly derives from it.** `sealed class Circle : Shape;` beside it compiles.
- **Another assembly cannot.** `sealed class Square : Lib.Shape;` and `sealed record Fish : Lib.Animal;` in a
  compilation that references the library each fail with CS9382, "a closed type from another assembly cannot be used
  as a base type".
- **The attribute is the compiler's.** `[System.Runtime.CompilerServices.IsClosedType]` on a class written by hand
  fails with CS8335, reserved for the compiler's use.

So a proxy generated in another assembly cannot subclass a closed class, though the symbol API calls it unsealed.

Not measured: whether the runtime refuses a type built at run time (`System.Reflection.Emit`, Castle DynamicProxy) that
derives from a closed class; the rule is the compiler's.
