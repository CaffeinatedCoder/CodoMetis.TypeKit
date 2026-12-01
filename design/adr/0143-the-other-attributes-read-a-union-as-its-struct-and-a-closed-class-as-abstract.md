# 0143. The other constraint attributes read a union as the struct or class it is and a closed class as abstract; `[Unsealed]` takes a closed class until 3.0.0

Date: 2026-12-01
Status: accepted

Context: 2026-12-01, issue #209, beside [decision 142](0142-union-type-and-closed-hierarchy-ask-the-compiler.md).
CMTK0010's ten unary attributes read a type's kind, sealedness, abstractness, record-ness and readonly-ness. Issue #209
asked what each answers for C# 15's new kinds before anything ships, since a changed answer that reports more under an
Error waits for 3.0.0 ([decision 34](0034-errors-fixed-within-major-version-warnings.md)). Measured 2026-12-01 with
Microsoft.CodeAnalysis 5.9.0 and 5.12.0 (KB-080, KB-081): a union is a sealed struct, readonly only when declared
`readonly union`, never a record; a `[Union] class` is a class, sealed or not as declared; a `closed` class or record is
abstract and not sealed, and only its own assembly can derive from it (CS9382).

## Decision

**No existing answer changes.** What CMTK0010 answered on 2.4.0-preview.2, from the symbol as above, stands:

| Attribute | A union | A closed class or record |
|---|---|---|
| `[Abstract]` | refused | admitted |
| `[Sealed]` | admitted (a struct; a `[Union] class` as declared) | refused |
| `[Record]` | refused | a closed record admitted |
| `[Concrete]` | admitted | refused |
| `[ReadOnlyStruct]` | a `readonly union` admitted, any other refused | refused |
| `[ValueObject]`, `[ClosedSet]`, `[Interface]`, `[FlagsEnum]` | refused | refused |
| `[Unsealed]` | a `[Union] class` not sealed admitted, a struct refused | admitted until 3.0.0 |

**`[Unsealed]` takes a closed class until 3.0.0.** A closed class is an abstract class the symbol API calls unsealed,
and no assembly but its own can derive from it, so the proxy or lazy-loading entity `[Unsealed]` exists for cannot. It
joins the abstract bases nothing derives from (`Enum`, `Delegate`, `MulticastDelegate`, `ValueType`, `Array`), which
`[Unsealed]` takes since 2.1.0: refusing either reports more under an Error, so both are refused at 3.0.0, on the roadmap.

**`[ClosedHierarchy]` proves `[Abstract]`.** A forwarding parameter that carries it admits only closed classes, which
are abstract; this reports less, which any version may.

## Consequences

- `TypeArgumentConstraintKindTests` holds every attribute's answer for C# 15's kinds against the oracle, with
  `[Unsealed]` over a closed class in `SilentUntilThree` beside the abstract bases; `UnionConstraintTests` holds the
  same answers under a compiler that compiles C# 15.
- The roadmap's 3.0.0 item for `[Unsealed]` names closed classes.
