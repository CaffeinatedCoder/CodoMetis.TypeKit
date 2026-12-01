---
verified: 2026-12-01
pins:
  - external .NET-runtime 11.0.0
  - external .NET-runtime 10.0.15
source: measured 2026-12-01 on macOS arm64 with a console project on `net10.0` (runtime 10.0.15) and `net11.0` (runtime 11.0.0) and no TypeKit, each built-in number converter of `JsonMetadataServices` called directly (`Write`, `Read`) with options whose `NumberHandling` is `WriteAsString`, `AllowReadingFromString` or `AllowNamedFloatingPointLiterals`; and a `DefaultJsonTypeInfoResolver` modifier setting `NumberHandling` on one type's contract, written by `JsonSerializer.Serialize` and by the contract's converter directly
turned-on: issue 334 (a value object ignored number handling set on its wrapped type's contract on .NET 11) and issue 212 (value objects over Decimal32, Decimal64, Decimal128 and BFloat16)
test: test/CodoMetis.TypeKit.Facts/KB082.cs
---

# KB-082. System.Text.Json 11's number converters apply the options' number handling when called directly, and only the serializer applies a contract's own

A converter is called directly when code other than the serializer calls its `Write` or `Read`, as a converter
of one's own does for a type it holds. For the serializer's built-in number converters
(`JsonMetadataServices.Int32Converter`, `DoubleConverter`, `HalfConverter` and the rest) the two runtimes differ:

| Called directly with options that say | .NET 10.0.15 | .NET 11.0.0 |
|---|---|---|
| `WriteAsString`, writing `1.0` | `1` | `"1"` |
| `AllowNamedFloatingPointLiterals`, writing `double.NaN` | `ArgumentException` | `"NaN"` |
| `AllowReadingFromString`, reading `"1"` | `InvalidOperationException` | `1` |

So on .NET 11 the converter reads the options' `NumberHandling` itself. On .NET 10 only the serializer applied
number handling, around the converter.

**A contract's own handling is still the serializer's alone.** A resolver may set `JsonTypeInfo.NumberHandling` on
one type's contract, and the serializer then applies that instead of the options'. The converter is not told: with
`WriteAsString` on the `double` contract and the options left `Strict`, `JsonSerializer.Serialize(1.0)` writes `"1"`
and the contract's converter, called directly with the same options, writes `1`, on both runtimes. Where the
contract says `Strict` over options that say `WriteAsString`, .NET 11's converter called directly writes `"1"` and
the serializer `1`.

**The types .NET 11 adds behave the same.** The converters for `Decimal32`, `Decimal64`, `Decimal128` and
`BFloat16`, which .NET 11 adds to `JsonMetadataServices`, apply the options' handling when called directly: `"1"`
under `WriteAsString`, `1.50` read from `"1.50"` under `AllowReadingFromString`, and a string refused under `Strict`.

**What it means here.** `GeneratedJsonPlan<T>` writes the wrapped value through its converter directly where that
writes what the serializer would, since a nested serializer call per value cost 35 to 40%. It decided that from the
effective handling alone, the contract's or else the options', which was right on .NET 10. On .NET 11 the converter
adds the options' handling, so a contract that says less than the options was written with the options' handling,
and a type the plan did not list as a number (the four above) was written without a contract's handling. Issue
334 has the plan decide from both handlings, so it is right on either runtime.

Whether the change is intended is not established: no breaking-change note for .NET 11 was read for it.
