# 0147. A resolver modifier leaves a value object out where `WhenWritingDefault` leaves its wrapped default out

Date: 2026-12-01
Status: accepted

Context: 2026-12-01, issue #324, found by `JsonParityTests`' System.Text.Json 11 sweep (#318). The documents promise
that a value object's JSON is its wrapped type's under whatever options the application uses
(`docs/json.md`, `JsonParityTests`). Under
`JsonIgnoreCondition.WhenWritingDefault` a class value object over its wrapped type's default, `Points.From(0)` in a
`sealed partial record Points : IValue<int>`, is written where an `int` 0 is left out. The serializer decides to leave
a property out before it asks any converter, by comparing the property with `default(TProperty)`, which for a class
is `null`. The condition reaches it three ways: `JsonSerializerOptions.DefaultIgnoreCondition`, a property's own
`[JsonIgnore(Condition = …)]`, and on System.Text.Json 11 a `[JsonIgnore(Condition = …)]` on the declaring type. The
first two are System.Text.Json 10's as well, so the defect is as old as class value objects. A struct value object
agrees with its wrapped type, since `From(0)` equals its `default`.

## Decision

**The base package has a resolver modifier, `ValueObjectJsonModifiers.WhenWritingDefault`, which the application
adds with `WithAddedModifier`.** For a property whose type is a value object and whose effective condition is
`WhenWritingDefault`, it sets `ShouldSerialize` to "the wrapped value is not the wrapped type's default". The effective
condition is read where the serializer reads it: the property's own `JsonIgnoreAttribute` (`AttributeProvider`), then
one on the declaring type, then the options' `DefaultIgnoreCondition`. A `ShouldSerialize` already set is kept, and
the property is written only where both write it. The value object's type arguments are reached through
`GeneratedValueObjectAttribute.Accept`, so nothing is made with `MakeGenericType`.

**Without it, the serializer's answer stands, and `docs/json.md` says so** ("Leaving out a default"), with the
modifier as the way out. A converter is never asked whether its value is a default, so nothing generated can reach
the decision, and an application's resolver is the application's to change.

Refused:

- **Documenting the limit alone** ("a class value object is default only when null; use a struct"). A record value
  object is the documented choice for a string-backed value on an EF entity (`docs/ef-core.md`), and an application
  with `DefaultIgnoreCondition = WhenWritingDefault` had no way to get the wrapped type's output.
- **Adding the modifier for the application**, in the ASP.NET Core package's JSON options for instance. It would change
  what an existing application writes on an upgrade, without a line of its own, and a host's options are not the
  only ones an application serializes with.
- **The modifier for class value objects only.** For a struct value object it answers what the serializer answers, so
  one rule for both is simpler to state and to test.

## Evidence

Measured 2026-12-01 on macOS 27 arm64, SDK 11.0.100, runtimes 10.0.15 and 11.0.0.

- **What a modifier sees.** A property's own `[JsonIgnore]` sets a `ShouldSerialize` the modifier cannot read, and
  `DefaultIgnoreCondition` sets none, on both runtimes and under both resolvers. `JsonPropertyInfo.AttributeProvider`
  is set under a source-generated context, and the declaring type's attribute is readable from it. A
  `ShouldSerialize` the modifier sets replaces the options' condition: `{"B":1}` for a holder of `C(0)` and `C(1)`, and
  a property's own `JsonIgnoreCondition.Never` still writes `{"A":0}`. Published with Native AOT for `net10.0` and
  `net11.0`, both resolvers, the same answers.
- **`ValueObjectJsonModifierTests`.** It covers eleven wrapped kinds (int, Guid, decimal, double, bool, DateTime,
  DateOnly, DateTimeOffset, TimeOnly, an enum, string), each with a struct and a class value object, at the wrapped
  default and at a value. Each runs under the three ways to set the condition (two on `net10.0`) and under both
  resolvers. With the modifier every value object writes its wrapped type's bytes. Without it the struct does too,
  and the class over a wrapped default other than a string's is written. Reverted, with the assignment of
  `ShouldSerialize` removed: 40 cells fail on `net10.0` and 60 on `net11.0`. Seeded without the declaring type, the
  20 type-attribute cells fail. Without the options, the 20 options cells fail.
- **Native AOT.** The smoke test's `aot` and `aot11` web consumers write a `sealed partial record Points : IValue<int>`
  through a source-generated context under `DefaultIgnoreCondition = WhenWritingDefault`: `{}` for `Points.From(0)`
  with the modifier, `{"Points":7,"Raw":7}` for 7, and `{"Points":0}` without it.

## Consequences

- `JsonParityTests`' System.Text.Json 11 sweep runs with the modifier, and #324's candidate leaves
  `test/oracles/candidates.json`.
- `test/oracles/axes.md` keeps the ignore conditions as an axis held by `ValueObjectJsonModifierTests`.
