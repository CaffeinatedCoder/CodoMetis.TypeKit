---
verified: 2026-12-03
pins:
  - external ASP.NET-Core 11.0.0
  - external ASP.NET-Core 10.0.15
source: a host without TypeKit, a group with one endpoint filter over endpoints that bind an int from a route value, a query value and a header and a record from a JSON body, on net10.0 (runtime 10.0.15) and net11.0 (runtime 11.0.0), macOS arm64 (test/CodoMetis.TypeKit.Facts/KB092.cs); the same requests under the Request Delegate Generator and published with Native AOT, and a filter on ASP.NET Core 9.0.23 (spikes/RejectedParameterFaults); dotnet/aspnetcore pull requests 64539 and 66221, read 2026-12-03
turned-on: issue 260 and decision 152 (whether a filter can say why a value object refused a route or query value)
test: test/CodoMetis.TypeKit.Facts/KB092.cs
---

# KB-092. A minimal API runs its endpoint filters when a route, query or header value failed to bind, with the status 400, and not when a body could not be read

| The request | The filter | The response without a filter's answer |
|---|---|---|
| binds | runs with the status `200` and the bound arguments | the handler's |
| a route, query or header value the parameter's `TryParse` refuses | runs with `Response.StatusCode == 400`; the failed argument is `default` | `400`, empty |
| a required route, query or header value is missing | the same | `400`, empty |
| a JSON body that cannot be read, malformed or refused by a converter | does not run | `400`, empty, or [KB-062](KB-062-asp-net-core-11-answers-a-refused-minimal-api-body-with-a-validation-problem.md)'s validation problem |
| any of the failures, while `RouteHandlerOptions.ThrowOnBadRequest` is on | does not run | the framework throws `BadHttpRequestException`, "Failed to bind parameter \"int number\" from \"abc\".", which quotes the value |

**What the filter returns is the response.** The handler does not run, and `next` returns an empty result that
leaves the `400` as it is.

**The filter is told nothing of the failure**: not which parameter, not the text, not the reason. Its `Arguments`
hold `default` for a parameter that failed, so an `int` of `0` and a struct that no factory made.

**A filter factory is given the handler's `MethodInfo`**, whose parameters keep their types, names and binding
attributes (`IFromRouteMetadata`, `IFromQueryMetadata`, `IFromHeaderMetadata`), under the Request Delegate Generator
and Native AOT as well. The endpoints are built on the host's first request, and a factory that throws fails that
request and every one after it.

**`ThrowOnBadRequest` is on in `Development`** by default, so there the developer exception page answers and no
filter runs. Under the Request Delegate Generator one case differs: an optional parameter (`int?`) whose value is
refused does not throw, and the filter runs.

**None of this is new in ASP.NET Core 11.** 10.0.15 answers every request as 11.0.0 does, and 9.0.23 runs a
filter with the `400` too. dotnet/aspnetcore#64539 (11.0, and 10.0.8 as #66221) changed what happens when an
endpoint's filter factories add no filter, which is how `AddValidation()` leaves an endpoint it has nothing to
validate on.

Under the Request Delegate Generator a missing body does not reach the filter, where under
`RequestDelegateFactory` it does.

Not measured: form values, `[AsParameters]`, and a filter beside `AddValidation()`.
