---
verified: 2026-11-29
pins:
  - external ASP.NET-Core 11.0.0
  - external ASP.NET-Core 10.0.15
source: a host without TypeKit, MapPost("/body", (Holder holder) => holder) over a record with a DayOfWeek property written by name, posted {"day":"Noday"}, with and without AddProblemDetails() and AddValidation(), on net10.0 (runtime 10.0.15) and net11.0 (runtime 11.0.0), macOS arm64
turned-on: HostConfigurationTests and FaultSetValueBindingTests, the AspNetCore README's "Binding" section, and issue 214
test: test/CodoMetis.TypeKit.Facts/KB062.cs
---

# KB-062. With `AddProblemDetails()`, ASP.NET Core 11 answers a JSON body a minimal API could not read with a validation problem that carries the converter's message

| Host | ASP.NET Core 10 | ASP.NET Core 11 |
|---|---|---|
| no problem details | `400`, empty | `400`, empty |
| `AddProblemDetails()` | `400`, empty | `400`, a validation problem: `"title":"One or more validation errors occurred."` and `"errors":{"$.day":["The JSON value could not be converted to System.DayOfWeek. Path: $.day \| LineNumber: 0 \| BytePositionInLine: 14."]}` |
| `AddValidation()` alone | `400`, empty | `400`, empty |

The message under the path is the `JsonException`'s. For a validated value object that is the generated converter's,
which names the value object and the rule and never the input, so on ASP.NET Core 11 a client of a minimal API reads
the rule's name, as a client of an MVC action already did. `UseStatusCodePages()` changes nothing there: the response
has its body already.

Not measured: `AddProblemDetails()` beside `AddValidation()` gave an empty 400 in the plain host, which was not
looked into, and a host on source-generated JSON.

Held per line by `KB062` since the facts run on `net11.0` too (2026-11-29); `HostConfigurationTests` holds the answer
for a value object on both targets.
