# 0146. `Patch<T>` keeps its converter factory and registry on `net11.0`, since a context compiled against `net10.0` names the factory

Date: 2026-12-01
Status: accepted

Context: 2026-12-01, issue #262; [Patch](../patch.md), "The converter, and Native AOT";
[decision 120](0120-a-net11-0-target-and-documented-floor-raises-join-a-minor.md) (a shared member behaves the same
on both targets) and [decision 136](0136-a-package-has-a-net11-0-asset-when-something-differs-there-and-every-package-s-tests-run-on-both-targets.md)
(a package gets a `net11.0` asset with the first code that differs there). `Patch<T>` reaches its converter through
`PatchJsonConverterFactory`, which runs the closed type's static constructor to fill a registry, the one
`[UnconditionalSuppressMessage]` (IL2059) of the base package, because the source generator refused an open generic
`[JsonConverter]` (SYSLIB1220). System.Text.Json 11 closes an open generic converter in both the reflection resolver
and the generator ([KB-084](../knowledge/KB-084-system-text-json-11-closes-an-open-generic-converter.md)). Issue #262
proposed the open converter on `net11.0` with no static constructor and no registry, if Native AOT and parity held.

## Decision

**`Patch<T>` keeps the factory, the registry and its suppression on every target.** The base package gets no
`net11.0` target from it.

The open converter itself holds (spikes/OpenGenericPatchConverter): under Native AOT on .NET 11 it reads and writes a
patch of a primitive, of a value object and of a listed class through a context, refuses what the value object
refuses, writes the same bytes, and needs the same types listed. What breaks is the factory. A context's generated
code names the converter the attribute named when the context was compiled. A library on the `net10.0` floor with a
context names `PatchJsonConverterFactory`, and in a `net11.0` application it runs against the `net11.0` asset, where
the factory has no registry to answer from: `NotSupportedException`, on the JIT and under Native AOT. That is decision
120's parity broken for a public member, and the issue's own condition for keeping the factory.

Refused:

- **The open converter on `net11.0` with the registry kept for the factory.** Old contexts work, but the static
  constructor and the IL2059 suppression stay on `net11.0`, which is what the issue set out to remove, and the
  converter becomes a public type on `net11.0` for no change a consumer can observe.
- **The factory on `net11.0` closing the converter with `MakeGenericType`.** It trades IL2059 for IL2055 and IL3050,
  and under Native AOT it has native code only where something else already compiled the closed converter.
- **The open converter with the converter kept internal.** The generator then reports SYSLIB1220 and SYSLIB1030 and
  generates no metadata for the patch, so every context fails (KB-084).

## Evidence

Measured 2026-12-01 on macOS 27 arm64, SDK 11.0.100, runtimes 10.0.15 and 11.0.0, by
[spikes/OpenGenericPatchConverter](../../spikes/OpenGenericPatchConverter/README.md), run on the JIT and published
with Native AOT for each target. Its table has every row; the deciding one:

| `old-context-read`: a `net10.0` library's context | `net10.0` | `net11.0` |
|---|---|---|
| JIT | the three states | `NotSupportedException`: `Patch<Code>` registered no JSON converter |
| Native AOT | the three states | the same `NotSupportedException` |

## Consequences

- Issue #262 is closed as not done, with the spike's table.
- [Patch](../patch.md) says why the open converter is not used on `net11.0`.
- The case reopens only with a major version that drops the factory, since a context compiled against an earlier
  2.x names it for as long as 2.x is current.
