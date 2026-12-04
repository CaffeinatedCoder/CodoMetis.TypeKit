# Spike: how does a closed set's member declare a name apart from its field?

**Status: run 2026-12-04, answered.** Issue 185, from the roadmap's "2.x, with a spike first".
[Decision 153](../../design/adr/0153-a-closed-set-s-member-declares-its-name-with-an-attribute-on-its-field.md)
records the choice.

**Question.** A closed set's member is named after its field everywhere: parsing, JSON, the EF Core column, the
OpenAPI enum and a fault's name. Renaming the field changes stored data and the wire contract. A name apart from
the field must be declared, not inferred, and must survive Native AOT. Three ways to declare it were on the table:
an attribute on the field, a constructor argument, and a key type on the set's interface. Which of them lets the
generators know the name at compile time, where they can check it and write it out as a constant?

**Answer: an attribute on the field, and only that.** The compiler folds an attribute's argument to a constant,
which the aspect reads as the value itself, whatever the expression was. A constructor argument reaches the aspect
as the initializer's source text, so a constant written by reference is unknown to it, and two members of one key
compile. A key type on the interface is a constructor argument with a type parameter around it and inherits the
same limit. Measured on .NET SDK 11.0.100 and Metalama 2027.0.10-preview, `net10.0`.

## The candidate

`Spike.Generators` holds a marker interface, `MemberNameAttribute`, and `NameAspect`, applied by a transitive fabric
as the real generators are. For each member the aspect introduces `Name` and `TryParse` from what it could read,
and `Seen()`, which returns what it saw of each declaration at compile time. `Spike.App` declares `Status`
(candidate A, every form an attribute's argument takes) and `Priority` (candidates B and C, a key and a label as
constructor arguments).

```bash
dotnet run --project Spike.App
dotnet build Spike.App -p:Refused=true     # the declarations the aspect must refuse
dotnet publish Spike.App -c Release -r osx-arm64 -p:Aot=true -o out/aot && ./out/aot/Spike.App
```

## Findings

| # | Claim | Result |
|---|---|---|
| 1 | The aspect reads an attribute's argument as its value | measured: `IAttribute.ConstructorArguments[0].Value` is the string for a literal, a constant of another type (`Wire.Shipped`), a constant expression (`Wire.Prefix + "." + nameof(Cancelled)`) and a raw string literal |
| 2 | The name is written into the generated code as a constant, exactly | measured: a name holding a quote, a backslash, a line break, non-ASCII text, a surrogate pair, `{0}` and `{{x}}` is equal, ordinally, to the declared one at run time, and reads back as its member |
| 3 | A member declared in another part of the set, and one declared with an escaped keyword, are read the same | measured: `SentBack` in a second `partial`, `@default` named `class` |
| 4 | A member without the attribute keeps its field's name, beside members that have one | measured: `Open` |
| 5 | The field's name of a member that declares one is no second name | measured: `TryParse("InProgress")` is `false` |
| 6 | What a name must not be is found at compile time | measured with `-p:Refused=true`: null, empty and a leading space (SPIKE101); a declared name that is another member's field name, and two declared names that differ only in case (SPIKE102). Two members that swap each other's field names are two names and build |
| 7 | Nothing looks for the name at run time, so Native AOT has nothing to keep | measured: published with `PublishAot`, no trim or AOT warning, and the binary prints what the JIT run prints |
| 8 | A constructor argument reaches the aspect as text | measured: `Seen()` returns `new(Keys.High, Wire.Prefix + "-high")` for `Priority.High`. The value `2` and the label `order-high` exist only when the constructor has run |
| 9 | So two members of one key, or of one label, compile | measured: `Priority.High` and `Priority.Urgent` both hold the key `2`, and `Low` and `Urgent` the label `low`. A check for it would run in the type's initializer, in every process, and its failure would be a `TypeInitializationException` at first use |

## What the findings decide

- **An attribute on the field** ([decision 153](../../design/adr/0153-a-closed-set-s-member-declares-its-name-with-an-attribute-on-its-field.md)).
  The generators know every name where the set is compiled, refuse a collision there, and write the names into
  `Parse`, the JSON converter and the names initializer as constants, as they write the fields' names today.
- **A name is a string.** Every generated way in and out of a set is text already: `Parse` and `IParsable`, a JSON
  dictionary key, the type converter, a route, query or header value, a fault's name. A number would be a second
  representation beside it, with a JSON token, a column type and an OpenAPI schema of its own, and a number as a
  constructor argument is finding 8's text. A member that needs a short stable key declares it as its name, `"1"`.
- **The name replaces the field's everywhere at once**, since each of those reads the one generated `Name` or the
  one generated comparison: nothing can carry one name while something else carries the other.
- **A set that declares no name is generated as before.** The aspect reads the field's name where no attribute is
  found, which is the only thing it read before.

Not measured here, and held by the tests of the port instead: JSON under each set of options, the EF Core column,
the OpenAPI enum, route and query binding, and a fault's problem.
