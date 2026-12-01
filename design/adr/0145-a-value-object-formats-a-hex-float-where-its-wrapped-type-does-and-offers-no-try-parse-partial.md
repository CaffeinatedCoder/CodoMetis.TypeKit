# 0145. A value object formats a hex float where its wrapped type does, and offers no `TryParsePartial`

Date: 2026-12-01
Status: accepted

Context: 2026-12-01, issue #319; [aspects](../aspects.md), [decision 120](0120-a-net11-0-target-and-documented-floor-raises-join-a-minor.md).
.NET 11 changes two things about the binary floating-point types a value object may wrap
([KB-083](../knowledge/KB-083-net-11-formats-x-as-a-hex-float.md)). `double`, `float` and `Half` format `"X"` and `"x"`
as an IEEE 754 hexadecimal float, `0X1.8P+0` for 1.5, with the culture's decimal separator, where .NET 10 throws
`FormatException`; `NumberStyles.HexFloat` reads one back, and the default styles do not. And `INumberBase<TSelf>`
gains `TryParsePartial`, which reads a number from the start of a text and gives the count of characters or bytes it
read. The issue asks that a value object format and parse as its wrapped type does on each target, with a row for
each, and that `TryParsePartial` be either offered or recorded as not.

## Decision

**The hex float needs no change, and is held per target.** The generated `ToString(format, provider)` and both
`TryFormat`s call the wrapped type's own, with a null provider as the invariant culture, so a value object over one
of the three writes the hex float on .NET 11 and throws as its wrapped type throws on .NET 10. The generated `Parse`
and `TryParse` call the wrapped type's `TryParse` with its default styles, so they reject a hex float on both
targets, with the `FormatException` that names the value object and the wrapped type and quotes nothing ([decision
27](0027-no-refusal-quotes-input.md)). `HexFloatFormatTests` holds each, and the Generators README says what `"X"` gives per target.

**A value object offers no `TryParsePartial`.** It would be a generated member only `net11.0` has, since the wrapped
types declare it only there, and decision 120's third rule keeps the generated members the same on every target:
an application that multi-targets would see two value objects under one name. It is not an interface a value object
implements either: a value object implements `IParsable` and its span and UTF-8 forms, never `INumberBase<TSelf>`,
which would make it a number with every operator. The README says to call it on the wrapped type and pass the value
to `From` or `TryFrom`.

Refused:

- **`TryParsePartial` generated on `net11.0` alone.** Decision 120's third rule, above.
- **`TryParsePartial` generated on both targets over the wrapped type's `TryParse` of a prefix.** It would answer
  differently from the wrapped type's own on .NET 11, which is the one thing a generated member must not do.
- **Reading a hex float in the generated `Parse`.** The wrapped type's default styles reject it, and a value object
  parses as its wrapped type does.

## Evidence

Measured 2026-12-01 on macOS 27 arm64, SDK 11.0.100, runtimes 10.0.15 and 11.0.0, `release/2.4.0`, Metalama
2027.0.9-preview: KB-083's table for the wrapped types, and `HexFloatFormatTests` for the value objects, a `double`
(record struct and record class), a `float` and a `Half`, each over zero, a negative value, the maximum, the
epsilon, NaN and an infinity, under `"X"`, `"x"`, `"X4"`, `"x0"` and `"X17"`, a null provider, the invariant
culture and `de-DE`, into a buffer large enough and one of four, under a `de-DE` current culture: every row equal to
the wrapped type's on both targets, 1,875 per target. Five hex texts rejected by `Parse` over a string, a span and
UTF-8, the type converter and `TryParse`, with no input in the message and no inner exception.

## Consequences

- The Generators README's "Parsing and formatting" states the `"X"` behaviour per target and the missing
  `TryParsePartial`; the changelog's 2.4.0-preview.3 says the same in one line.
- Should a later decision add `TryParsePartial`, it is on every target, which means the `net10.0` assets need a
  partial parse of their own; this record is then replaced.
