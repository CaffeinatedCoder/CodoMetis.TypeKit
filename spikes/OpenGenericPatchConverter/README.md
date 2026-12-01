# Spike: can `Patch<T>` on `net11.0` name an open generic converter and drop its registry?

**Status: run 2026-12-01, answered: no.** Issue #262; led to
[decision 146](../../design/adr/0146-patch-t-keeps-its-registry-on-net11-0.md).

**Question.** System.Text.Json 11 closes an open generic `[JsonConverter(typeof(Converter<>))]` over the type's
arguments, in the reflection resolver and in the source generator ([KB-084](../../design/knowledge/KB-084-system-text-json-11-closes-an-open-generic-converter.md)).
Can the base package's `net11.0` build give `Patch<T>` that attribute, with no static constructor, no registry and
no `[UnconditionalSuppressMessage]` (IL2059), and keep Native AOT, the three states, the bytes, and the types a
source-generated context must list, while `net10.0` keeps the factory?

**Answer: the converter holds, the package does not.** Under Native AOT on .NET 11 the open converter reads and
writes a patch of a primitive, of a value object and of a listed class through a context, refuses what the value
object refuses, and needs the same types listed as the factory does. But a context compiled against the `net10.0`
asset names `PatchJsonConverterFactory` in its generated code, and on the `net11.0` asset that factory has no
registry to answer from: `old-context-read` throws, on the JIT and under Native AOT. A library on the `net10.0` floor
with a context, used by a `net11.0` application, is that case. Keeping the factory working on `net11.0` keeps the
static constructor and the suppression, which is what the issue set out to remove, so the package keeps today's path
on both targets.

## The candidate

- `Candidate/` is a copy of `Patch<T>` reduced to what the question needs, built for `net10.0` and `net11.0`: on
  `net10.0` the factory and the registry as shipped, on `net11.0` `[JsonConverter(typeof(PatchJsonConverter<>))]`
  and no static constructor. `Code` stands for a value object, a struct with a closed converter of its own that
  refuses lower case; `Address` for a class of the application's. The converter's contract is the package's
  (`GeneratedJson.TypeInfo`, referenced from `src/`).
- `Old/` is a library on `net10.0` with a context, compiled against the candidate's `net10.0` asset.
- `App/` is built for both targets and prints one row per check. `-p:Aot=true` publishes it with Native AOT and the
  reflection resolver left on, so that it can be measured too. `-p:PublicConverter=false` keeps the converter
  internal, as it is in the package today.

```bash
dotnet run --project App -f net11.0
dotnet publish App -f net11.0 -c Release -p:Aot=true -o out/aot-net11.0 && out/aot-net11.0/App
```

## Findings

Measured 2026-12-01 on macOS 27 arm64, SDK 11.0.100, runtimes 10.0.15 and 11.0.0, ILCompiler 10.0.15 and 11.0.0.

| Row | `net10.0`, the factory | `net11.0`, the open converter | Both, Native AOT |
|---|---|---|---|
| `context-read`, `context-write`: a value object, a null string, a listed class | the three states; `{"Code":"ABC","Note":null,"Address":{"Street":"Main"}}` | the same | the same |
| `context-refused`: lower case for the value object | `JsonException`, the value object's message | the same | the same |
| `context-unlisted-class`: a context that does not list `Address` | refused, naming `Address` and the context | the same: the generator lists no `T` behind the converter | the same |
| `context-int`: `Patch<int>`, nothing listed | `Value(3)` | the same | the same |
| `reflection-root-read`, `-write`: a `Patch<Code>` as the root | `Value(ABC)`, `"ABC"` | the same | the same |
| `reflection-read`, `-write`: the record | the three states | the same | refused on both targets: the serializer's own constructor converter for the record has no native code, whatever the properties are |
| `old-context-read`: `Old`'s context, compiled against `net10.0` | the three states | **`NotSupportedException`: `Patch<Code>` registered no JSON converter** | **the same** on `net11.0` |

**Visibility.** With the converter internal, the generator reports SYSLIB1220 for each patch ("is not a converter
type or does not contain an accessible parameterless constructor") and SYSLIB1030, generates no metadata for the
patch, and every context row throws `NotSupportedException`. The converter would have to become public on `net11.0`.

**No trim or AOT warning** in either publish but the spike's own suppressed reflection calls.

## What it decided

[Decision 146](../../design/adr/0146-patch-t-keeps-its-registry-on-net11-0.md): `Patch<T>` keeps the factory, the
registry and its one suppression on every target, and the base package gets no `net11.0` target from it (decision
136's condition is not met). Issue #262 is closed as not done, with this table.
