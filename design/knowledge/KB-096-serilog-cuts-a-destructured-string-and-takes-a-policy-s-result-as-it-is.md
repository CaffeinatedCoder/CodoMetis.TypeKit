---
verified: 2026-12-09
pins:
  - Serilog 4.0.0
  - external Serilog 4.4.2
source: Serilog's source at v4.0.0, v4.4.0 and Serilog/v4.4.2 (re-read 2026-12-09, the three files are byte for byte those of v4.4.0), src/Serilog/Capturing/PropertyValueConverter.cs (CreatePropertyValue, TruncateIfNecessary, TryConvertEnumerable), Capturing/DepthLimiter.cs and Policies/ProjectedDestructuringPolicy.cs, unchanged between the two in what this entry states; a logger without TypeKit, on Serilog 4.0.0, net10.0 and net11.0 (test/CodoMetis.TypeKit.Facts/KB096.cs)
turned-on: issue 399 and decision 154 (how the Serilog satellite's policy returns a value object's text)
test: test/CodoMetis.TypeKit.Facts/KB096.cs
---

# KB-096. Serilog cuts a destructured string to its limit, and takes a destructuring policy's result as it is

| What is captured | Under `ToMaximumStringLength(n)` |
|---|---|
| a string, destructured (`{@Text}`, or a property of a destructured object) | longer than `n`: its first `n - 1` characters and `…`; otherwise whole |
| a string, not destructured (`{Text}`) | whole |
| a value stringified (`{$Value}`) | its `ToString()`, cut as above |
| a `ScalarValue` a destructuring policy builds | as the policy built it, never cut |
| what a policy hands back to the `ILogEventPropertyValueFactory` it is given, as `Destructure.ByTransforming` does | captured as Serilog captures that value: a string is cut as above |

`n` is at least 2; the default is `int.MaxValue`.

**Depth.** Serilog asks a policy at the depth of the value it destructures. The factory it passes in answers
`ScalarValue.Null` when that depth is `ToMaximumDepth`, as it does for every value beneath an object at the maximum,
and writes "Maximum destructuring depth reached." to `SelfLog`. So a type `ByTransforming` turns into a string is null
at the maximum depth, where a string property beside it is captured. A policy that builds its own scalar is captured
at any depth.

**Collections.** A list or a dictionary keeps `ToMaximumCollectionCount` items; Serilog counts them before it asks
a policy about any item.

No public member of Serilog reads the limits back: `LoggerConfiguration` and `PropertyValueConverter` hold them in
private fields.
