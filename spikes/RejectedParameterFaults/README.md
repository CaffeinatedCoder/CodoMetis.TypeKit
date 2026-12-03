# Spike: can an endpoint filter give a rejected route or query value its fault back?

**Question.** [Decision 39](../../design/adr/0039-value-object-s-fault-does-become.md) left a refused value-object
input with no fault in the response, and named what would reopen it: ASP.NET handing a binding failure to a hook
without `ThrowOnBadRequest` ([spikes/ValidationFaults](../ValidationFaults/README.md)). Issue 260 says a minimal-API
endpoint filter is that hook. Does the filter see the failure, for which positions, on which hosts and targets, and
can it say which rule refused the value, under Native AOT, without the base package changing?

**Answer: yes for a route, query and header value, on `net10.0` and `net11.0`, and not without one addition to the
base package.** Measured 2026-12-03 with ASP.NET Core 10.0.15 and 11.0.0, SDK 11.0.100, against value objects woven
by the real generators, endpoints compiled by `RequestDelegateFactory`, by the Request Delegate Generator, and
published with Native AOT. A filter on the endpoint or its group runs when binding failed, sees the status `400`
and answers in its place. It is given neither the parameter nor the reason, so it reads the raw value again and
asks the value object. From a `Type` alone that needs the value object's `Parse` behind something that is not
generic, which the base package does not have: the visitor of `GeneratedValueObjectAttribute` hands over a type
parameter that is not constrained to `IParsable<TSelf>`. A refused body never reaches the filter, and on ASP.NET
Core 11 the framework answers that one itself.

```bash
dotnet run --project spikes/RejectedParameterFaults/Host -f net11.0                 # RequestDelegateFactory
dotnet run --project spikes/RejectedParameterFaults/Host -f net11.0 -p:Rdg=true     # the Request Delegate Generator
dotnet publish spikes/RejectedParameterFaults/Host -f net11.0 -r osx-arm64 -p:Aot=true -o out/aot && out/aot/Host
```

Each run is every request below, in `Production` and in `Development`, under seven setups: no filter; a filter
that watches; one that answers every `400`; no filter with `AddProblemDetails()`; the candidate
(`Host/RejectedValueFilter.cs`); the candidate with `AddProblemDetails()`; and that with
`RouteHandlerOptions.ThrowOnBadRequest` off. `Domain/TextEntry.cs` is the stand-in for the base package's addition,
written by hand on the three value objects.

## Findings

| # | Claim | Result |
|---|---|---|
| 1 | A filter runs when a route, query or header value failed to bind, for a refused value, an unreadable one and a required one that is missing, also an optional (`Quantity?`) and a list (`Quantity[]`). It sees `Response.StatusCode == 400`, and what it returns is the response. The handler does not run, and `next` returns an empty result | ✅ |
| 2 | That is no change of ASP.NET Core 11: 10.0.15 answers every request as 11.0.0 does, and 9.0.23 runs the filter with `400` too, for a filter added directly, by a factory, and after a factory that passes through. dotnet/aspnetcore#64539 (11.0, in 10.0.8 as #66221) is about an endpoint whose filter factories add no filter | ✅ |
| 3 | The filter's `Arguments` hold `default` for each parameter that failed: a `Quantity` of `0`, which `Create` refuses. A filter that reads its arguments on a `400` reads values that were never created | ✅ |
| 4 | A body whose value object refuses and a malformed body never reach the filter: the request delegate returns before the pipeline, compiled either way. A missing body reaches it under `RequestDelegateFactory` and not under the generator | ✅ |
| 5 | **On ASP.NET Core 11.0.0 with `AddProblemDetails()`, the framework answers a refused or malformed JSON body itself**, with no filter: a validation problem, `{"errors":{"$.email":["Email refused the JSON value (NoAt). See …"]}}`, the JSON path as the key and the converter's message as the error. On 10.0.15 it is an empty `400` still | ✅ |
| 6 | In `Development`, `ThrowOnBadRequest` is on and no filter runs: the developer exception page answers with the exception's text, which quotes the input ("Failed to bind parameter \"Quantity seats\" from \"0\""). With `ThrowOnBadRequest` off the filter runs as in `Production`. Under the generator one case differs: an optional value that is refused does not throw, and the filter runs | ✅ |
| 7 | The factory's `MethodInfo` gives each parameter's type, name and binding attributes, under the generator and Native AOT as well, which is all the filter needs to find the raw value: `[FromRoute]`, `[FromQuery]` and `[FromHeader]` by their metadata interfaces, and for a parameter with none the route value when the endpoint's pattern has the parameter, the query value otherwise | ✅ |
| 8 | The candidate, on both targets, under the generator and Native AOT without one trim or AOT warning: `GET /route/0` answers `{"errors":{"seats":["Quantity refused the input (NotPositive). …"]}}`, three refused parameters are three entries, a header is keyed by its header name, a list by its parameter with one entry per refused element, and a missing required value stays the framework's empty `400`. A request that bound costs one comparison of the status | ✅ |
| 9 | Under Native AOT `Results.ValidationProblem` is a `500` unless the host called `AddProblemDetails()`: "JsonTypeInfo metadata for type 'Microsoft.AspNetCore.Mvc.ProblemDetails' was not provided". The package's fault responses call it already | ✅ |
| 10 | The route with nothing new in the base package, the generated type converter through `TypeDescriptor.GetConverter(type)`, works under Native AOT at run time and is refused at build time: IL2026 and IL2111 from the one call. It also gives the fault only inside the exception's message | ❌ |

## Consequences

- **What can be built**: an opt-in filter for a route, a group or the whole application, on both targets, that
  answers a validation problem keyed by the name the client sent, for every value-object parameter outside the body.
  It parses again only when the status is already `400`.
- **What it needs from the base package**: the value object's `Parse` reachable from its `Type`, and the fault as
  data. The stand-in is a second generated attribute, `TextEntry<TValueObject>` with `TValueObject :
  IParsable<TValueObject>`; the fault it returns here is the message's text, where the real one has the generated
  `Parse` hand it over.
- **What stays out**: a body, which the filter never sees and ASP.NET Core 11 answers itself (finding 5); a
  `Development` host, unless it turns `ThrowOnBadRequest` off (finding 6); a required value that is missing, which no
  value object refused; and MVC, which reports binding in its own model state.
- **Not measured**: `[AsParameters]`, form values, and a filter beside `AddValidation()`.
