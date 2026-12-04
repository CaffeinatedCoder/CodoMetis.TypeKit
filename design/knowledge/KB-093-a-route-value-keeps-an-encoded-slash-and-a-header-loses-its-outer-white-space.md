---
verified: 2026-12-04
pins:
  - external ASP.NET-Core 11.0.0
  - external ASP.NET-Core 10.0.15
source: a host without TypeKit with a string parameter bound from a route segment, a catch-all, the query string and a header, on net10.0 (runtime 10.0.15) and net11.0 (runtime 11.0.0), macOS arm64, through the test server and, for the header's white space, over a socket to Kestrel (test/CodoMetis.TypeKit.Facts/KB093.cs); RFC 9110, section 5.5
turned-on: issue 185 and decision 153 (which text a closed set's declared name can be, and where it can arrive)
test: test/CodoMetis.TypeKit.Facts/KB093.cs
---

# KB-093. A route value arrives decoded except for an encoded slash, and a header's value arrives without the white space around it

| Where the text is sent | What the parameter holds |
|---|---|
| a route segment, percent-encoded | the text, decoded: a space, `?`, `&`, `=`, `"`, a backslash, `%`, `+`, `{0}` |
| a route segment, with a slash encoded as `%2F` | the text with `%2F` still in it: `a/b` arrives as `a%2Fb` |
| a route segment, with a slash written out | nothing: the slash ends the segment, and the route does not match (404) |
| a catch-all, `{**text}` | a slash written out arrives as a slash, and `%2F` still arrives as `%2F` |
| the query string, percent-encoded | the text, whole, a slash included; `%2F` sent as `%252F` arrives as `%2F` |
| a header | the text as sent, without the spaces and tabs before and after it |

**So text that holds a slash cannot be sent as a route value and read back as it was.** Neither form of the
slash delivers it: one ends the segment, the other stays encoded. A type whose `TryParse` compares the text with
names it knows, an enum or a closed set, does not find a name with a slash from a route, and the request is a 400.

**White space around a header's value is no part of the value** (RFC 9110, 5.5), and Kestrel's parser drops it
before the application sees the header. The test server hands a header over as the client object holds it, so
this one is measured over a socket.

Not measured: HTTP/2 and HTTP/3 header fields, a form value, and a server other than Kestrel.
