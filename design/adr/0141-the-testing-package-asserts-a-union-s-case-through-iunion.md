# 0141. The Testing package asserts a union's case with `ShouldBeCase<TCase>()` on `IUnion`, on its `net11.0` asset

Date: 2026-12-01
Status: accepted

Context: 2026-12-01, issue #210, which asks for `NotFound fault = result.ShouldBeErrorCase<NotFound>();` on `net11.0`,
and leaves the name, an `Option` sibling and the task forms to the pull request.
[Decision 136](0136-a-package-has-a-net11-0-asset-when-something-differs-there-and-every-package-s-tests-run-on-both-targets.md)
gives the Testing package a `net11.0` asset with the first code that differs there.

Measured 2026-12-01 on SDK 11.0.100 (C# 14 and 15), in a file-based program against the built package:

| Declaration | `x.M<TCase>()` |
|---|---|
| `extension<T, TError>(Result<T, TError> result) { public TCase M<TCase>() }` | CS1061: no such member |
| `extension<T>(List<T> list) { public TCase M<TCase>() }` | CS1061 |
| `extension<T>(List<T> list) { public U M<U>(U u) }`, called `list.M("a")` | binds: the type argument is inferred |
| `extension<T>(List<T> list) { public U M<U>(U u) }`, called `list.M<string>("a")` | CS1061 |
| `extension(List<int> list) { public TCase M<TCase>() }` | binds |
| `extension(IUnion union) { public TCase M<TCase>() }`, called on a union struct | binds, the union boxed |
| a classic `this Result<T, TError>` extension | needs all three type arguments, `M<int, OrderFault, NotFound>()` |

So a member a test calls as `result.ShouldBeErrorCase<NotFound>()` cannot be declared for every `Result`: the
compiler binds explicit type arguments to an extension member only in a non-generic extension block, and a `Result`'s
own type arguments make the block generic.

## Decision

**`ShouldBeCase<TCase>()` extends `IUnion`, and a test reaches the union through the assertion that hands it back.**
`NotFound missing = result.ShouldBeError().ShouldBeCase<NotFound>();`. It fails unless the union holds a `TCase`, or a
case that is one, reads the case through `IUnion.Value`, so a union written by hand works too, and names the expected
case and the union and the case it found, never their content. A union's `default`, which holds no case, fails with
its own message. It is `UnionAssertions`, in the package's `net11.0` asset only, where `IUnion` exists.

**No `Option` sibling and no `Result` one.** The assertion is on the union, so `option.ShouldBeSome().ShouldBeCase<Cat>()`
and a success value of a union need nothing more.

**No task forms.** A `Task<OrderFault>` is no `Task<IUnion>`, and a form on `Task<TUnion>` would be a generic block,
which the compiler would not bind. The task is awaited through `ShouldBeError()`'s or `ShouldBeSome()`'s own form:
`(await task.ShouldBeError()).ShouldBeCase<NotFound>()`. `AsyncAssertionTests` exempts the member by name, with this
record as the reason.

**The woven call is measured.** The Generators tests, which the fabric weaves at C# 15 on `net11.0`, reference the
package and assert on a validated value object whose error is a union (`UnionFaultTests`). So does a third project of
the smoke test's `net11` consumer, on the packages: its restore chooses the Testing package's `lib/net11.0` asset. The
`net10.0` asset has no such member, and a call there does not compile (`UnionAssertionTests`).

Refused:

- **`ShouldBeErrorCase<T, TError, TCase>()`, the name the issue asks for, as a classic extension method.** A test would
  write all three type arguments, which is the match the assertion exists to save.
- **`ShouldBeErrorCase(out NotFound fault)`**, whose type argument the `out` variable gives. It binds, but it reads as
  a `TryGet` and has no task form either.
- **A wrapper the assertion returns, `result.ShouldBeError().Case<NotFound>()` on a struct of TypeKit's.** It is
  `ShouldBeCase` with a second type to learn.

Consequences: the oracle kit enumerates the public surface of the `net10.0` assemblies only, so a claim names the
calls its sentence goes through (`ShouldBeError`, `ShouldBeSome`) and not `UnionAssertions.ShouldBeCase`. That gap is
issue #330.
