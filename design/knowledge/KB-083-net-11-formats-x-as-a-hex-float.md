---
verified: 2026-12-01
pins:
  - external .NET-runtime 11.0.0
  - external .NET-runtime 10.0.15
source: measured 2026-12-01 on macOS arm64 with a console project on `net10.0` (runtime 10.0.15) and `net11.0` (runtime 11.0.0) and no TypeKit, `double`, `float` and `Half` formatted with `"X"`, `"x"` and `"X4"` under the invariant culture and `de-DE`, and the hex texts parsed with the default styles; the members of `double` and `INumberBase<TSelf>` named `TryParsePartial`, and the names of `NumberStyles`, read by reflection; https://learn.microsoft.com/dotnet/core/whats-new/dotnet-11/libraries
turned-on: issue 319 (a value object over double, float or Half formats "X" as its wrapped type does) and decision 145 (a value object offers no TryParsePartial)
test: test/CodoMetis.TypeKit.Facts/KB083.cs
---

# KB-083. .NET 11 formats a binary floating-point number as a hex float under `"X"`, and its default parsing does not read one

On .NET 11, `double`, `float` and `Half` take the format `"X"` and `"x"`, with an optional precision, and write an
IEEE 754 hexadecimal float. On .NET 10 the same call throws `FormatException`.

| Formatted | .NET 10.0.15 | .NET 11.0.0, invariant | .NET 11.0.0, `de-DE` |
|---|---|---|---|
| `1.5.ToString("X")` | `FormatException` | `0X1.8P+0` | `0X1,8P+0` |
| `1.5.ToString("x")` | `FormatException` | `0x1.8p+0` | `0x1,8p+0` |
| `(-0.1).ToString("X")` | `FormatException` | `-0X1.999999999999AP-4` | `-0X1,999999999999AP-4` |
| `1.5.ToString("X4")` | `FormatException` | `0X1.8000P+0` | `0X1,8000P+0` |
| `double.NaN.ToString("X")` | `NaN` | `NaN` | `NaN` |

`float` and `Half` write the same for 1.5. The decimal separator is the culture's, so the text depends on the
provider like any other number format.

**Reading it back needs a style the default does not include.** `NumberStyles.HexFloat` is new in .NET 11. Under the
default styles (`Float | AllowThousands`), `TryParse` answers `false` for `0x1.8p0`, `0X1.8P+0`, `0X1,8P+0` and
`1.8p0` on both runtimes, for all three types.

**`TryParsePartial` is new on `INumberBase<TSelf>`.** .NET 11 declares three overloads, over a `string`, a
`ReadOnlySpan<char>` and a `ReadOnlySpan<byte>`, each taking `NumberStyles` and an `IFormatProvider` and giving the
value and the number of characters or bytes read; `double` implements them. .NET 10 has none.
