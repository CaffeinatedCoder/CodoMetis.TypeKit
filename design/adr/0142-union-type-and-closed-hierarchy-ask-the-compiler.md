# 0142. `[UnionType]` and `[ClosedHierarchy]` constrain a type argument to a C# 15 union or closed class, as the compiler says it is

Date: 2026-12-01
Status: accepted

Context: 2026-12-01, issue #209; [analyzers](../analyzers.md), the attribute kinds of
[decision 81](0081-six-more-kinds-of-type-argument.md). C# 15 adds unions and `closed` classes, and no `where T : union`
or `where T : closed`: `where T : IUnion` admits any implementer, and a closed class as a bound admits its subtypes. The
analyzers reference Microsoft.CodeAnalysis 5.0.0, the oldest compiler a consumer can load them into, which compiles
neither. Discovery is never by name (AGENTS.md). Measured 2026-12-01 (`spikes/UnionSymbols`, KB-080):

| What the analyzer can read | 5.0.0 | 5.9.0 | 5.12.0, SDK 11.0.100's |
|---|---|---|---|
| `ITypeSymbol.IsUnion`, `IsClosed` | absent | public, `[Experimental("RSEXPERIMENTAL006")]` | public |
| `[Union]` on `union Pet(Cat, Dog)` in source | (no C# 15) | not in `GetAttributes()` | not in `GetAttributes()` |
| `[Union]` on the attribute form, `[Union] struct S : IUnion`, and on any union from metadata | in `GetAttributes()` | the same | the same |
| `[IsClosedType]` on a `closed` class, in source or from metadata | from metadata only | never | never |
| `IUnion` without `[Union]` | | `IsUnion` false | `IsUnion` false |

So the attributes the issue proposed reading, `UnionAttribute` and `IsClosedTypeAttribute` resolved as symbols, are not
where a C# 15 compiler shows them: read that way, every union of the consumer's own project and every closed class
would be refused under an Error. Only the compiler's own `IsUnion` and `IsClosed` answer for both.

## Decision

**Two attributes in the base package**, beside the others in `TypeArgumentConstraints.cs`, checked by CMTK0010:

- **`[UnionType]`** admits a union, declared with `union` or in the attribute form, a struct or a class: what the compiler
  matches by its cases. `[Union]` would collide with `System.Runtime.CompilerServices.UnionAttribute`.
- **`[ClosedHierarchy]`** admits a `closed` class or record, the root whose subtypes a `switch` covers, and not a subtype.
  `[Closed]` reads like `[ClosedSet]`, and `closed` is a contextual keyword.

Messages: "is not a union", "is not a closed class or record". A forwarding type parameter satisfies either only by
carrying it; no C# constraint excludes a type that is no union or a closed class's subtype. A union is not always sealed
(a `[Union] class` may be derived from), so `[UnionType]` proves nothing else.

**The analyzer asks the running compiler.** `CompilerKinds` reads `ITypeSymbol.IsUnion` and `IsClosed` once, by
reflection on the interface the host compiler loaded, since the analyzer's 5.0.0 reference has neither. Where the host
has no such property, a compiler that cannot compile C# 15, the type's `UnionAttribute` or `IsClosedTypeAttribute`,
resolved from the compilation by metadata name, decides: what such a compiler reads from metadata (measured with
5.0.0). The property is the compiler's API, not a name of the consumer's.

**No new rule, and Error.** Both report under CMTK0010, an Error since 2.0.0, as decision 81's six did in 2.1.0: a
breach needs the new attribute, which no build before 2.4.0 can contain
([decision 118](0118-an-error-may-learn-a-form-only-new-api-can-write.md)), so no build that worked fails on update
([decision 34](0034-errors-fixed-within-major-version-warnings.md)). A new rule would ship at Warning; there is none.

## Consequences

- The verifier tests run Microsoft.CodeAnalysis 5.0.0, so `TypeArgumentKinds` writes C# 15's kinds as that compiler
  reads them (`Candidates11`, on .NET 11's reference assemblies): a union in the attribute form, a closed class as an
  abstract class with `[IsClosedType]`. The compiler's own answer is held by `UnionConstraintTests` in
  `CodoMetis.TypeKit.Unions.Tests`, on 5.9.0 with `union` and `closed` declared in source and from metadata, and by the
  smoke test's `net11` consumer, a woven class library whose build Metalama's compiler runs.
- 5.9.0 marks the properties experimental. Should a compiler drop them, `CompilerKinds` falls back to the attributes,
  which refuses source unions and closed classes; `UnionConstraintTests.The_compiler_has_its_own_answer` fails first
  when the test projects' Roslyn moves.
