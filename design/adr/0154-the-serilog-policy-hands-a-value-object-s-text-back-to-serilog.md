# 0154. The Serilog policy hands a value object's text back to Serilog, which applies its own limits to it

Date: 2026-12-09
Status: accepted

Context: 2026-12-09, issue #399, the roadmap's gap "The Serilog policy ignores `ToMaximumStringLength`". [Decision 41](0041-sensitive-value-object-declares-tostring-serilog.md)'s
policy logged a value object, and since then a closed set, as `new ScalarValue(value.ToString())`. Serilog takes a
policy's result as it is ([KB-096](../knowledge/KB-096-serilog-cuts-a-destructured-string-and-takes-a-policy-s-result-as-it-is.md)),
so the text skipped the cut Serilog applies to every string it destructures: under
`Destructure.ToMaximumStringLength(n)` a long value object reached every sink whole. Serilog's own way to log a type as
something else, `Destructure.ByTransforming`, hands its projection back to the `ILogEventPropertyValueFactory` it is
given, which applies the string limit and the depth limit. The limits themselves are private to Serilog: no public
member reads them.

## Decision

**The policy hands the text back to the factory, as `ByTransforming` does,** and returns what it answers. The limits
are then Serilog's, applied by Serilog, on every Serilog 4.x the package runs on; the package reimplements none.

- **A value object's text is cut like any destructured string**, whatever it wraps, to its first `n - 1` characters
  and `…`. It is a string in the event (decision 41), so the limit the application set for strings applies to it, a
  `Guid`'s or a number's text included.
- **At `ToMaximumDepth` it is null**, as a transformed type is, and as its `Value` was without the package. One level
  above, it is its text. Before, it was its text at the maximum depth too, where nothing else beneath an object is
  captured.
- **`ToMaximumCollectionCount` was never bypassed**: Serilog counts a list's items before it asks a policy about one,
  and a value object is no collection.

Rejected: cutting the text in the policy. The limit is not readable from the policy without reflection over Serilog's
privates, which Native AOT and the next Serilog release both break, and a copy of the rule would drift from Serilog's.
