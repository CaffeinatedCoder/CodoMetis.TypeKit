---
verified: 2026-11-29
pins:
  - external ASP.NET-Core 11.0.0
  - external ASP.NET-Core 10.0.15
source: a host without TypeKit, AddOpenApi() and MapGet("/plain").Produces(200).Produces(409).Produces(404).Produces(202), its document read on net10.0 (runtime 10.0.15, Microsoft.AspNetCore.OpenApi 10.0.12) and on net11.0 (runtime 11.0.0, Microsoft.AspNetCore.OpenApi 11.0.0), macOS arm64
turned-on: ComposedFaultResponseTests, whose operation without a fault response kept the order its statuses were declared in, and issue 214
test: test/CodoMetis.TypeKit.Facts/KB061.cs
---

# KB-061. ASP.NET Core 11 writes an operation's response statuses in ascending order

An operation that declares 200, 409, 404 and 202, in that order, is written with the responses `200, 409, 404, 202` by
ASP.NET Core 10 and `200, 202, 404, 409` by ASP.NET Core 11.

So on ASP.NET Core 11 an operation TypeKit adds no fault response to is ascending as well, like the ones it sorts.
The test's comparison with a host without TypeKit holds on both.

Not measured: a range such as `4XX` and `default` among them, and an MVC action.

Held per line by `KB061` since the facts run on `net11.0` too (2026-11-29); `ComposedFaultResponseTests` compares the
operation with the same host without TypeKit on both targets.
