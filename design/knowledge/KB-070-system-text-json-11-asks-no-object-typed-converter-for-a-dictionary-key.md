---
verified: 2026-11-29
pins:
  - external .NET-runtime 11.0.0
  - external .NET-runtime 10.0.15
source: measured 2026-11-29 on macOS arm64 with a console project on `net10.0` (runtime 10.0.15) and `net11.0` (runtime 11.0.0) and no TypeKit, a `JsonConverterFactory` whose converter is a `JsonConverter<object>` that overrides `ReadAsPropertyName` and `WriteAsPropertyName`, named by `[JsonConverter]` on a struct and registered on the options, and a second factory whose converter is typed to the struct; each struct written and read as the key of a `Dictionary<,>` and as a value
turned-on: issue 298 (a dictionary keyed by an `Option` is refused in the serializer's words on .NET 11), decision 136, and the `net11.0` branch of `NotWireTypeTests` and `RefusalLinkTests`
test: none, the facts project runs on net10.0 until it has a net11.0 run (issue 300); NotWireTypeTests holds what a dictionary keyed by an Option answers on both targets
---

# KB-070. System.Text.Json 11 no longer hands a dictionary key to a converter typed `object` that a factory returned for another type

A `JsonConverterFactory` may answer for a type `T` with a converter typed `object`. The serializer wraps it in a
`CastingConverter<T>`. For a value it calls the converter's `Read` and `Write` through the wrapper on both
runtimes.

**For a dictionary key the two runtimes differ.** With a `Dictionary<T, int>` written or read:

| Converter the factory returns | .NET 10.0.15 | .NET 11.0.0 |
|---|---|---|
| `JsonConverter<object>`, by `[JsonConverter]` on `T` | its `WriteAsPropertyName` and `ReadAsPropertyName` are called | `NotSupportedException`: "The type 'T' is not a supported dictionary key using converter of type 'System.Text.Json.Serialization.Converters.CastingConverter`1[T]'" |
| `JsonConverter<object>`, registered on the options | called | the same `NotSupportedException` |
| `JsonConverter<T>` | called | called |

So on .NET 11 the wrapper answers for the key itself, and an override of the two members on the converter behind it
is never reached. A converter typed to `T` is asked as before.

**What it means here.** `NotWireTypeJsonConverterFactory` returns one class typed `object` for every `Option`,
`Result` and `Fault`, since a converter typed per type would need `MakeGenericType`, which failed under Native AOT
for these structs (its remarks). As a value each is refused with TypeKit's message on both runtimes. As a dictionary
key it is refused on .NET 11 too, by the serializer and in the serializer's words, without the link to the README
(issue 298). The exception type is the same and no content is in the message.

Whether the change is intended is not established: no breaking-change note for .NET 11 was read for it.
