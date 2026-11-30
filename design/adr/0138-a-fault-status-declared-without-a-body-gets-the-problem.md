# 0138. A fault status the endpoint declares without a body gets the problem response

Date: 2026-11-30
Status: accepted

Context: 2026-11-30, issue #312; [OpenAPI](../openapi.md), fault responses
([decision 49](0049-fault-responses-client-can-act.md)). On 2026-10-18 the maintainer decided to keep a response an
endpoint declares itself at a fault status as it is declared, and the AspNetCore README said so: with `Produces(404)` or
`[ProducesResponseType(404)]`, "the document doesn't add the problem schema there, though the wire still answers a
problem". The transformer added `fault`, `rule` and the problem types only to a declared response that has content.

A consumer moving from 2.3.1 on ASP.NET Core 10 to 2.4.0-preview.1 on ASP.NET Core 11 lost the problem type of an
operation's only error response. The endpoint answers a fault mapped to 401 and, on another path,
`TypedResults.Unauthorized()`. Measured 2026-11-30 (`ASP_NET_writes_the_declared_status_without_content`):

| The endpoint declares | ASP.NET Core 10 | ASP.NET Core 11 |
|---|---|---|
| an `UnauthorizedHttpResult` among its results | no 401 | `"401": { "description": "Unauthorized" }` |
| `Produces(401)`, with or without a content type, or `[ProducesResponseType(401)]` on a minimal API | the same bodiless 401 | the same |
| `[ProducesResponseType(401)]` on an `[ApiController]` action | a `ProblemDetails` 401 under MVC's media types | the same |

So on ASP.NET Core 11 a bodiless typed result declares the status the fault answers, though the consumer declared nothing
there, and the document said the 401 has no body on a path where the endpoint answers a problem.

## Decision

**A response the endpoint declares at a status its fault answers, with no content, gets the problem response the
transformer adds where the status is not declared**: the `application/problem+json` content that refers to the problem
schema, and the description with the problem types where the declared one is the reason phrase or empty. A description
the endpoint wrote is kept, as on a declared problem. The response is then the one the endpoint gets without the
declaration, byte for byte, on both targets.

- **A bodiless declaration says nothing of a body.** Adding the problem contradicts nothing the endpoint declared, and
  the endpoint answers the status with a problem on the fault's path.
- **A declared body is still kept.** A response with content that is no problem, such as `Produces<string>(404,
  "text/plain")`, is kept as declared, and one that is a problem gets `fault` and `rule` as before
  ([issue 299](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/issues/299) for several types at one status).
- **A response that refers to a component response** is the host's and is left alone.

This replaces the 2026-10-18 decision for a bodiless declaration only. Tested across the ways an endpoint declares a
bodiless status (`Produces(401)`, with a content type, `[ProducesResponseType(401)]`, an `UnauthorizedHttpResult` among
the results) × minimal API and MVC × every document version × a host that inlines the problem schema
([decision 95](0095-a-fix-is-tested-across-its-input-class.md)).

Refused: adding the problem only where a typed result declared the status. The transformer reads an `ApiResponseType`
with a `void` type in both cases and cannot tell them apart without reading where the metadata came from, and a
consumer's `Produces(401)` is no more a statement that the 401 has no body than the typed result's is.
