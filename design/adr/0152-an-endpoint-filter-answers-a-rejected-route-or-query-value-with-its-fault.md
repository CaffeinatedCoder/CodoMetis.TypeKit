# 0152. An endpoint filter answers a rejected route, query or header value with its fault, and the base package hands it the value object's Parse

Date: 2026-12-03
Status: accepted

Supersedes [decision 39](0039-value-object-s-fault-does-become.md).

Context: 2026-12-03, issue #260. Decision 39 left a refused value-object input without its fault in the response,
since the one hook ASP.NET gave a binding failure needed `ThrowOnBadRequest` for the whole host, and named what
would reopen it: a hook without that. [spikes/RejectedParameterFaults](../../spikes/RejectedParameterFaults/README.md)
measured that hook on ASP.NET Core 10.0.15 and 11.0.0, under `RequestDelegateFactory`, the Request Delegate
Generator and Native AOT
([KB-092](../knowledge/KB-092-a-minimal-api-runs-its-filters-on-a-value-that-failed-to-bind-and-not-on-a-body.md)):
a minimal API runs its endpoint filters when a route, query or header value failed to bind, with the status
already 400, and what the filter returns is the response. The filter is told neither the parameter nor the reason,
and its arguments hold `default`. A body that cannot be read returns before the filters, and ASP.NET Core 11
answers that one itself once the host calls `AddProblemDetails()`
([KB-062](../knowledge/KB-062-asp-net-core-11-answers-a-refused-minimal-api-body-with-a-validation-problem.md)).
None of it is new in ASP.NET Core 11, so nothing here waits for a servicing release.

## Decision

**`WithValueObjectFaults()`, in `CodoMetis.TypeKit.AspNetCore` on both targets, adds an endpoint filter to an
endpoint or a group.** When the status is 400 it reads the raw text of each value-object parameter outside the body
again, asks the value object whether it reads the text, and answers a validation problem keyed by the name the
client sent, with what each refused value's `Create` answered: `{"errors":{"page":["TooLarge"]}}`. Text the wrapped
type cannot read is `Unreadable`. A 400 that no value object explains is passed on as it is.

**It reads again exactly what binding read.** `[FromRoute]`, `[FromQuery]` and `[FromHeader]` by their metadata
interfaces and the name each gives; a parameter with none from the route where the endpoint's pattern has it, the
query otherwise; one text per element for an array, a header's split at its commas; and for a single value several
values of one name joined by a comma, which is the text the framework hands `TryParse`. `RefusedValueTests` sends
every row to a host with the filter and one without, so a difference between the two readings is a failing row.

**The base package gains `GeneratedParsableAttribute<TValueObject>`,** which the generators put on every value
object they give a `Parse`. Its `Reads` calls that `Parse` from a `Type` alone and hands over the fault. The spike
looked for a way without it and found none that Native AOT takes: the visitor of `GeneratedValueObjectAttribute`
hands over a type parameter that is not constrained to `IParsable<TSelf>`, since not every value object parses;
how a wrapped type is parsed is the generators' choice among several strategies, so the satellite cannot parse the
wrapped value itself; and `TypeDescriptor.GetConverter(type)` works at run time under Native AOT and is refused at
build time, IL2026.

**The fault travels with the refusal, not in its message.** `GeneratedFactories.OrFormatException` leaves the
fault in the `FormatException`'s data under a key private to the base package, and `Reads` takes it from there.
No code reads a fault out of a sentence. The data holds nothing the message does not already name, and never the
input.

**Faults are written as they print, unqualified.** An entry belongs to one parameter, whose type has one fault
type, so the names cannot meet as two fault types' can in a `Result`'s problem
([decision 49](0049-fault-responses-client-can-act.md)).

**The host calls `AddProblemDetails()`, and is refused where it has not.** Under Native AOT a validation problem
without the problem details service is a 500, "JsonTypeInfo metadata for type 'ProblemDetails' was not provided",
on the one path nobody tries before production. The filter factory throws instead, on the host's first request,
naming the call. An endpoint without a value-object parameter gets no filter and asks for nothing.

**Opt-in, and not part of `AddTypeKit()`.** It changes what a 400 says, which a client may already read, and it is
set on endpoints, where `AddTypeKit()` configures the OpenAPI options.

## What stays out

- **A body.** No filter sees it. ASP.NET Core 11 answers it with the converter's message under the JSON path; on
  ASP.NET Core 10 it stays an empty 400, as the README's "Binding" says.
- **A host with `ThrowOnBadRequest` on**, which `Development` is by default: the framework throws before the
  filters. The README shows the line that turns it off.
- **A required value that is missing, and a parameter that is no value object.** Neither was refused by a
  value object, and the filter says nothing about them, so a 400 with a refused `int` beside a refused value
  object lists the value object alone.
- **`[AsParameters]` and form values.** Enumerating an arbitrary type's properties is reflection the trimmer does
  not follow, and a form is read once. Not measured, and not reached.
- **Closed sets.** A closed set parses by name and has no fault to hand over. It does not carry the attribute.
- **MVC**, which reports binding in its own model state (spikes/ValidationFaults, finding 4).
- **A value object built by generators before 2.4.0** carries no attribute and gets the empty 400 as before.
- **The OpenAPI document.** The filter adds no response to it; `.ProducesValidationProblem()` does.

Refused:

- **Reading the fault from the exception's message.** The message is for a reader, and its wording is free to
  change.
- **An ambient collector that the generated `TryParse` reports to.** It would spare the second parse and lose the
  parameter's name, and it puts request state behind every `TryParse` in the process.
- **Generated binding of another kind (`BindAsync`)**, which would change how every value object binds to report
  one case.
- **`TypeDescriptor.GetConverter` with a suppression.** It needs none of the base package's addition and gives
  the fault only in a message.

## Evidence

- spikes/RejectedParameterFaults: the candidate answers on both targets, under the generator and Native AOT,
  without one trim or AOT warning.
- `KB092` (facts, both targets): what a filter sees for each position, and that a body and a throwing host reach
  none.
- `GeneratedParsableAttributeTests`: every value object of the probes carries the attribute exactly where it
  parses, and over 21 texts each answers as its own `TryParse` and `Parse` do, the fault included.
- `RefusedValueTests`: 34 requests, each sent with and without the filter, on both targets.
- Seeded 2026-12-03, each caught: the refusal carries no fault (10 rows of `GeneratedParsableAttributeTests`); the
  filter parses whatever the status (`A_request_that_bound_is_not_parsed_again`); one name's values are read apart
  where the framework joins them ("a query value given twice"); a header list is not split at its commas.
- The consumer smoke test's `aot` host, published with Native AOT for both targets: a refused route value and an
  unreadable query value answer `{"code":["NotUpperCase"],"limit":["Unreadable"]}`.
