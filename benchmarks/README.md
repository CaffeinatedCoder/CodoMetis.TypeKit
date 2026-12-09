# Benchmarks

Value objects and `Option`/`Result` against the types they stand in for, with BenchmarkDotNet. Each
category's baseline is the raw type doing the same work.

```bash
dotnet run -c Release --project benchmarks/CodoMetis.TypeKit.Benchmarks -- --filter '*'
```

Run before a release and after a change to a template. What must hold is held by tests instead:
`AllocationAndNumberHandlingTests` fails when a generated member allocates more than the wrapped
type does.

## Results

2026-09-28, Apple M4 Max, .NET 10.0.12, `--job short`: ratio to the raw type, allocation per
operation. The short job's error is about ±10%.

| Operation | Ratio | Allocated |
|---|---|---|
| Equality (`OrderId` against `Guid`) | 1.01 | — |
| Dictionary lookup | 1.02 | — |
| Sort 1,000 (`Amount` against `decimal`) | 1.05 | — |
| Sort 1,000 (enum-backed against the enum) | 0.63 | — |
| `Parse` | 0.98 | — |
| `TryFormat` | parity | — |
| JSON read / write | 1.06 / 1.00 | same bytes |
| `Create` against the same rule returning a nullable fault | 0.93 | — |
| `Create` → `Map` → `Bind` → `Match` against branches | 1.93 | — |

The JSON row was measured again with `--job medium` after the converter started writing through the
options' own converter for the wrapped type, which makes its bytes identical to the wrapped type's
under any options (1.03 / 0.99 before that change, on the same job).

A result pipeline costs about a nanosecond per item over hand-written branches: the delegate calls
that `Map` and `Bind` are made of. Against Vogen:
[spikes/ValueObjectPerformance](../spikes/ValueObjectPerformance/README.md).

A closed set read from JSON by its converter (`ClosedSetBenchmarks`), 2026-12-09, Apple M4 Max, .NET 10,
`--job short --inProcess`, the last member of a set of 3 and of 32. Before #396 the converter made a
string of the token; it now compares the token with each name as UTF-8:

| Read | Before | After |
|---|---|---|
| Value, set of 3 | 26.0 ns, 40 B | 13.8 ns, — |
| Value, set of 32 | 30.8 ns, 40 B | 31.9 ns, — |
| Key, set of 3 | 30.7 ns, 40 B | 20.6 ns, — |
| Key, set of 32 | 37.7 ns, 40 B | 38.3 ns, — |

The string overload of `ValueTextEquals`, tried first, also allocated nothing but took 143 ns on the set
of 32: it transcodes each name on each comparison.
