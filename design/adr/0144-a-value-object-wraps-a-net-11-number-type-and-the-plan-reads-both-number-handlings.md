# 0144. A value object wraps a number type .NET 11 adds, with no new asset, and the JSON plan decides a direct call from both number handlings

Date: 2026-12-01
Status: accepted

Context: 2026-12-01, issue #212; [aspects](../aspects.md), [decision 136](0136-a-package-has-a-net11-0-asset-when-something-differs-there-and-every-package-s-tests-run-on-both-targets.md).
.NET 11 adds `Decimal32`, `Decimal64` and `Decimal128` in `System.Numerics`, IEEE 754 decimals that keep their
scale, and `BFloat16`, with generic math and a built-in System.Text.Json converter each. The issue asks that a value
object over each get the surface its wrapped type supports on a `net11.0` consumer, that the JSON be the wrapped
type's byte for byte, and that EF Core 11 and the OpenAPI schema be measured. Decision 136 expected no `net11.0`
asset for it: the generators read the wrapped type's interfaces, and the wrapped type is the application's.

## Decision

**A value object over one of the four needs nothing new.** In a `net11.0` project woven by Metalama 2027 each gets
`From`, `Value`, `MinValue` and `MaxValue`, `Parse` and `TryParse` over text, a span and UTF-8, `ToString` and both
`TryFormat`s, `CompareTo` and the comparison operators, the type converter, the JSON converter, and the operators it
declares (decision 122). No generated member is new, and none differs by target (decision 120's third rule). Each
answers what the wrapped type answers. Neither the Generators package nor the base package gets a `net11.0` asset:
`ValueObjectJsonAspect` finds the built-in converter as the static property of `JsonMetadataServices` typed
`JsonConverter<T>` in the consumer's own compilation, which names `Decimal128Converter` and its siblings on
`net11.0`, and the base package names no type of .NET 11. Decision 136's sentence holds.

**`GeneratedJsonPlan<T>` calls the converter directly only where neither number handling changes the output.**
On .NET 11 the serializer's number converters apply the options' number handling themselves, and only the serializer
applies a handling a resolver sets on the contract ([KB-082](../knowledge/KB-082-system-text-json-11-number-converters-apply-the-options-number-handling.md)).
The plan decided from the effective handling alone, the contract's or else the options', which is right on .NET 10
only. The one `net10.0` asset runs on both runtimes, so the rule is one that holds on both:

- A type the plan lists as a number (the fourteen of .NET 10) is written directly only where neither the contract's
  nor the options' handling has `WriteAsString` or `AllowNamedFloatingPointLiterals`, and a string token is read
  directly only where both are `Strict`. Otherwise through the serializer, as before.
- Any other type is written and read directly unless its contract sets a handling other than the options'. On .NET
  10 the serializer applies no number handling to it; on .NET 11 the four new number types are among them, and their
  converters apply the options' handling as the serializer would. A `Guid` under the web defaults still goes directly.

**EF Core is left as EF Core 11 has it.** No provider here maps any of the four, and EF refuses the model with "could
not be mapped because it is of type 'Decimal128'". A value object over one is refused the same way, naming the
property and the value object. That is loud, so it is out of scope, as the issue allows. `NumberTypeMappingTests`
holds the refusal on SQLite, PostgreSQL and SQL Server, and fails the day a provider maps one.

**The OpenAPI schema needs nothing.** ASP.NET Core 11 gives each of the four a component of its own, `{"type":
["number","string"],"pattern":…}`, and a value object's component holds the same schema; as a query parameter
ASP.NET writes `{"type":"string"}` for each, since none is on its list of parameter types, and so it does for the
value object.

**Nothing converts through `double`.** The issue asks whether .NET 11's correctly rounded decimal-to-floating
conversions change a value object's output. `DecimalJsonConverters` reads and writes a `decimal` by the reader's and
the writer's decimal members; the generated members call the wrapped type's own (`GeneratedFormatting`,
`GeneratedParsing`, `GeneratedArithmetic`); and `IConvertible`, whose `ToDouble` would convert, is generated only
for a wrapped type that implements it, which none of the four does. The JSON, parsing, formatting and arithmetic rows
of both targets are the same before and after.

Refused:

- **A `net11.0` asset for the base package that lists the four in the plan's number types.** It would be the only
  code of that asset, and it would not fix the plan: listed or not, a number whose contract says less than the
  options was written with the options' handling on .NET 11.
- **Every number through the serializer whenever the options have a number handling.** Right on both runtimes, but a
  nested call per value cost 35 to 40% (measured 2026-09-28), and the web defaults have `AllowReadingFromString`.
- **The listed types' defect to an issue of its own.** It is found by this issue's measurement and ships in the same
  release; the fix is one rule for both.

## Evidence

Measured 2026-12-01 on macOS 27 arm64, SDK 11.0.100, runtimes 10.0.15 and 11.0.0, `release/2.4.0` at 924660a,
Metalama 2027.0.9-preview.

**The surface.** `GeneratedSurface.Net11.verified.txt` holds eight value objects over the four types: plain with and
without the operator interfaces, record classes, and a validated one. Each implements `IParsable`, `ISpanParsable`,
`IUtf8SpanParsable`, `IFormattable`, `ISpanFormattable`, `IUtf8SpanFormattable`, `IComparable`, the comparison
operators and, for a plain one, `IMinMaxValue`; none implements `IConvertible`.

**Parity, per member.** `Net11NumberTypeTests` compares each of 7 value objects with its wrapped type over a catalogue
of values (zero, negative zero, one, a value with a trailing zero, the bounds, the epsilon, NaN, an infinity), 14
formats under a null provider, the invariant culture and `de-DE`, into a buffer large enough and one of two, 21 texts
to parse (thousands separators of either culture, exponents, named literals, an overflow, hex, empty), and every
pair for the comparison and equality, under a `de-DE` current culture: no disagreement. `ArithmeticParityTests` adds 6
rows, every operator unchecked and checked: none.

**JSON.** `JsonParityTests` gains 9 number families on `net11.0` (the four types, two record classes, a validated
one, a `Decimal128` NaN and a `BFloat16` infinity) and a `double` NaN on both targets, each under six option
handlings, and a new axis: the contract's handling set by a resolver beside the options'. On `net11.0` 93 of 811
cells failed before this record and none after; on `net10.0` none failed before or after. Among the 93: a value
object over a `Decimal128` wrote `1.50` where its contract said `WriteAsString`, and one over a `double`, an `int` or
a `Half` wrote `"0.25"` where its contract said `Strict` over options that write numbers as strings.

**ASP.NET Core 11.** `NumberTypeSchemaTests`: 61 cells over the four OpenAPI versions, components and inlined, a
property, a nullable, a dictionary and a query parameter, all equal to the wrapped type's.

**EF Core 11.0.0.** SQLite, Npgsql and SQL Server, with and without `UseTypeKit()`: `InvalidOperationException` at
model build for each of the four and for a value object over each.

**Native AOT.** The smoke test's `aot11` consumer publishes a value object over `Decimal128` with the addition it
declares and one over `BFloat16`, through a context that lists neither wrapped type, and prints the JSON of a record
holding them and a dictionary keyed by one, `WriteAsString`, a read from a string, `ToString("F3")` and a parse:
`{"Price":3.75,"Signal":0.5,"Counts":{"3.75":1}} "3.75" 3.750 3.750 -2`.

## Consequences

- The generators' rule that a value object gets what its wrapped type supports reaches the four types with no code;
  the docs' "Numbers" section names them, and the changelog's 2.4.0-preview.3 "Added".
- `GeneratedJsonPlan<T>` reads both handlings. A host whose resolver sets number handling per type gets the wrapped
  type's bytes on .NET 11, for the fourteen number types too, which is in the changelog's "Fixed".
- A provider that maps one of the four fails `NumberTypeMappingTests`, and the value object is then mapped as every
  other is, which a test of its own holds then.
