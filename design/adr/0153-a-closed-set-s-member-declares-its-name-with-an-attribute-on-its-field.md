# 0153. A closed set's member declares its name with an attribute on its field, and that name is its only one

Date: 2026-12-04
Status: accepted

Context: 2026-12-04, issue #185, from the roadmap's "2.x, with a spike first" (proposed in the review of
2026-10-13). A closed set's member was named after its field everywhere: parsing, JSON, the EF Core column, the
OpenAPI enum and a fault's name. Renaming a field therefore changed stored data and the wire contract, and
`docs/comparison.md` sent a reader who needed a name apart from the identifier to another library.
[spikes/ClosedSetExternalNames](../../spikes/ClosedSetExternalNames/README.md) compared three ways to declare the
name on Metalama 2027.0.10-preview: an attribute on the field, a constructor argument, and a key type on the set's
interface.

## Decision

**`[MemberName("in-progress")]`, in `CodoMetis.TypeKit.ClosedSets`, on a member's field, declares the member's
name.** The base package gains the attribute and nothing else. The generators read it where they generate the set,
as the constant the compiler folded its argument to, and write that constant wherever they wrote the field's name:
the names initializer, `TryParse` and `Parse` with and without `ignoreCase`, `IParsable`, and the JSON converter's
four methods. Nothing reads the attribute at run time, so Native AOT keeps nothing for it.

**The declared name is the member's only name.** `Name` answers it, and everything else reads `Name` or the
generated comparison: `ToString()`, `QualifiedName` (`OrderStatus.in-progress`), the type converter, a value
object over the set, `GeneratedClosedSetAttribute.Names` and with it the OpenAPI enum and the union classifier's
schema, `ClosedSetConverter<TSet>` and with it the column, and a fault's name in a problem. The field's name of a
member that declares one is read by nothing, ordinally or ignoring case. An alias that still read it would make
one member two names, and a stored row could then hold either.

**`Match`'s parameters stay named after the fields.** They are C# that the author writes at a call, not data, and
a declared name need not be an identifier.

**A name is a string.** Every generated way in and out of a set is text: `Parse`, a JSON dictionary key, the type
converter, a route, query or header value, a fault's name. A number would be a second representation beside it,
with a JSON token, a column type and an OpenAPI schema of its own, and it could only be a constructor argument,
which the generators cannot read (below). A member that needs a short stable key declares it as its name, `"1"`,
and it is the string `"1"` in JSON and in a text column. A numeric column stays an enum's job, as the guide's "When
an enum is still the right choice" says.

**What a declared name cannot be fails the build, CMTK1024, an Error.** A name that is null, empty, or starts or
ends with white space; a name another member has, declared or its field's; a name that differs from another
member's only in case, which `TryParse(name, ignoreCase: true)` cannot tell apart; and the attribute on a field of
the set that is none of its members, where it would name nothing. An Error in a minor version, since only code
that uses the attribute this version adds can be reported
([decision 118](0118-an-error-may-learn-a-form-only-new-api-can-write.md)).
CMTK1021 keeps what it reported, in the same words: two fields that differ only in case, where neither declares a
name, and two members whose `Match` parameters are one name, which declared names do not keep apart.

**Outside a closed set the attribute is reported by the analyzer, CMTK0015, a Warning.** On an enum's member or a
field of any other type the generators never see it, the code compiles, and the name it was meant to replace is
the one stored and sent. A Warning, as every analyzer rule new in a minor is
([decision 34](0034-errors-fixed-within-major-version-warnings.md)). Inside a closed set the rule is silent, so one
declaration gets one report.

**A set that declares no name is generated as before.** The generators read the field's name where they find no
attribute. `GeneratedSurface.verified.txt` gained the new probes' members and changed no line of an existing set.

## Why not the other two

- **A constructor argument, `new("in-progress")`.** The aspect has a field initializer as its source text. A name
  written as a constant by reference, `new(Wire.Shipped)`, is unknown to it (spike, finding 8), so a collision
  could only be found when the type initializes, in every process, as a `TypeInitializationException` at first use
  (finding 9). It also takes the first constructor parameter of every set that already has one for its data.
- **A key type on the interface, `IClosedSet<TSelf, TKey>`.** The key is a constructor argument, with the same
  limit, and a second interface beside the first would split everything that discovers a set by its interface.

## What stays out

- **A name for the set itself.** `QualifiedName` and a fault's qualified name still start with the type's own
  name, with its nesting chain. A host that publishes qualified fault names and renames a fault set changes them.
- **A number as the name's type**, above.
- **An alias, or reading the field's name beside the declared one**, above. Rows and clients that hold the old
  name move when the name is declared, as they move when a field is renamed.
- **A naming policy for a whole set** (`snake_case` for every member). A policy infers the names, and the issue
  asks for names that are declared and survive a rename.
- **A slash in a route segment.** ASP.NET Core leaves an encoded slash encoded in a route value
  ([KB-093](../knowledge/KB-093-a-route-value-keeps-an-encoded-slash-and-a-header-loses-its-outer-white-space.md)),
  so a member whose name holds one is not found from a route and the request is a 400. The name is allowed: JSON,
  the column, the query string and a header carry it. The guide says so.

## Evidence

- spikes/ClosedSetExternalNames: findings 1 to 9, the last two for the candidates not taken; published with Native
  AOT without a warning.
- `MemberNameTests` (generators, both targets): the names; the field's name read by nothing; `Match`'s parameters;
  and `Every_way_in_and_out_carries_the_one_name`, every member of eight shapes of set, with and without declared
  names, through `TryParse`, `IParsable`, JSON as a value and as a dictionary key, and the type converter, under
  four sets of serializer options, each written as the serializer writes that string.
- `BuildOutcomeTests`: ten refused declarations with CMTK1024 and its reason, two fields that differ only in case
  under declared names still CMTK1021 for `Match`, and two declarations that must build (names swapped between two
  members; names that are generated members' names).
- `ClosedSetMemberNameMappingTests` (EF Core, SQLite): every member stored as its name and read back as itself,
  the query's constant, a row holding the field's name refused, a JSON collection column.
- `ClosedSetMemberNameHttpTests` (ASP.NET Core): the document's enum for a property, a route, a query and a header
  parameter on each OpenAPI version; route, query and header binding; a body and a response; a fault's problem; a
  value object over the set.
- `MisplacedMemberNameAnalyzerTests`: six kinds of field outside a closed set reported, a closed set and a fault
  set silent, another attribute of the same simple name silent.
- `KB093` (facts, both targets): what a route, a query and a header value deliver.
