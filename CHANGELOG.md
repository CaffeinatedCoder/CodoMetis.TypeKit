# Changelog

All notable changes to CodoMetis.TypeKit and its satellite packages.

The packages share one version number (the `Version` property in `Directory.Build.props`) and
are released together, so a version appears here even when a given package saw no change in it.
Versions follow [Semantic Versioning](https://semver.org/). Entries are newest first.

A version's heading reads `## <version> — Unreleased` until the release is prepared, when it gets
the release date. The release workflow refuses a tag whose section still says `Unreleased`, and the
section is the GitHub release's notes.

## 2.4.0-preview.6 — Unreleased

### Changed

- Generators: the package still requires `Metalama.Framework` 2027.0.13-rc, as 2.4.0-preview.5 does, so this version is a preview too.

## 2.4.0-preview.5 — 2026-12-21

### Changed

- Generators: the package now requires `Metalama.Framework` 2027.0.13-rc, the second release candidate of Metalama 2027.0, where 2.4.0-preview.4 required 2027.0.12-rc. A project that references `Metalama.Framework` itself moves with it ([#415](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/issues/415)).

## 2.4.0-preview.4 — 2026-12-09

### Added

- Closed sets: `[MemberName("in-progress")]` on a member's field gives the member a name apart from the field, so the field can be renamed without changing stored rows or what clients send. The declared name is the member's only name: in `Name`, `ToString()`, `Parse` and `TryParse`, JSON values and dictionary keys, the EF Core column, the OpenAPI enum, configuration and a fault's problem. `Match`'s parameters stay named after the fields. A name that is null, empty or has white space around it, two members with one name or with names that differ only in case, and the attribute on a field that isn't a member fail the build (CMTK1024); on a field outside a closed set the analyzer warns (CMTK0015). A set that declares no name is generated as before ([Give a member a name of its own](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.4.0-preview.4/docs/closed-sets.md#give-a-member-a-name-of-its-own), #185).
- ASP.NET Core: `WithValueObjectFaults()`, on an endpoint or a group, answers a route, query or header value that a value object refused with a validation problem naming the parameter and the rule, `"errors":{"page":["TooLarge"]}`, where a minimal API answered an empty 400. A request that binds isn't parsed again. A body isn't covered, and `Development` needs `ThrowOnBadRequest` off ([Why a route or query value was refused](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.4.0-preview.4/src/CodoMetis.TypeKit.AspNetCore/README.md#why-a-route-or-query-value-was-refused), #260).
- Core: on .NET 11, `ValueObjectUnionClassifier` reads a C# 15 union whose cases include a value object or a closed set as the same union over the underlying types reads: `union(OrderId, int)` reads `5` as `union(Guid, int)` does, where it threw a `JsonException` that called the number ambiguous. Add it once with `options.TypeClassifiers.Add(new ValueObjectUnionClassifier())`, or name it on a union with `[JsonUnion(TypeClassifier = …)]`. A token two cases share is still refused ([The wrapped type's JSON](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.4.0-preview.4/docs/json.md#the-wrapped-types-json), [#322](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/issues/322)).
- Value objects guide: how to store a value object over `Decimal32`, `Decimal64`, `Decimal128` or `BFloat16` on EF Core 11, which maps none of them: a value converter of your own for the value object, to text or to `decimal`, and what each column then compares and holds ([Numbers](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.4.0-preview.4/docs/value-objects.md#numbers), [#388](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/issues/388)).
- EF Core: a closed set's `.Name` in a query reads the column the set is stored in, the name `[MemberName]` declares included: `Where(s => s.Status.Name == "in-transit")`, `StartsWith`, `OrderBy`, `GroupBy` and projections run in the database, where EF refused them. `.QualifiedName` translates too, and both are NULL for a nullable set without a member. A column your own converter stores is still refused ([Closed sets](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.4.0-preview.4/src/CodoMetis.TypeKit.EntityFrameworkCore/README.md#closed-sets), [#398](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/issues/398)).

### Changed

- Analyzers: CMTK0003 now warns at tasks you hold in a local, a private field, an array or a list when nothing reads them but a `Task.WhenAny`, `Task.WhenEach` or `Task.WaitAny` whose answer you drop, `await Task.WhenAny(first, second);`, which loses every result. It is a Warning, under the same id. In a build that treats warnings as errors, that can report code that built before: read the task again, use the winner, or discard the task with `_ =` ([Tasks you hold and never read again](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.4.0-preview.4/src/CodoMetis.TypeKit.Analyzers/README.md#cmtk0003), [#401](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/issues/401)).
- Generators: a closed set's JSON converter reads a value or a dictionary key without allocating, where it made a string of every token (40 bytes for `Cancelled`); it compares the token with each member's name as UTF-8, and reads what it read before ([#396](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/issues/396)).
- Generators: the package now requires `Metalama.Framework` 2027.0.12-rc, the first release candidate of Metalama 2027.0, where 2.4.0-preview.3 required 2027.0.10-preview. A project that references `Metalama.Framework` itself moves with it ([#393](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/issues/393)).

### Fixed

- Testing: a failure on a `Result` whose error is an exception prints the exception's type and message, and each inner exception's, as `TimeoutException ("The store did not answer.")`, where it printed the whole `ToString()` with every stack trace. The exception is the failure's `InnerException` ([Testing](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.4.0-preview.4/src/CodoMetis.TypeKit.Testing/README.md), [#397](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/issues/397)).
- Serilog: `Destructure.ToMaximumStringLength(n)` now cuts a value object's or a closed set's text as it cuts any string, to `n - 1` characters and `…`, where the text was logged whole. At `Destructure.ToMaximumDepth` it is now `null`, as Serilog logs every value that deep, where it was its text ([CodoMetis.TypeKit.Serilog](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.4.0-preview.4/src/CodoMetis.TypeKit.Serilog/README.md), [#399](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/issues/399)).

## 2.4.0-preview.3 — 2026-12-03

### Added

- Generators: on .NET 11, a value object can wrap a C# 15 union or a `closed` class, and is written to JSON as what it wraps, byte for byte. A source-generated context, which Native AOT needs, lists the union or the closed class beside the value object ([Unions and closed classes](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.4.0-preview.3/src/CodoMetis.TypeKit.Generators/README.md#unions-and-closed-classes), [#223](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/issues/223)).
- Generators README: on .NET 11, `"X"` formats a value object over a `double`, `float` or `Half` as a hex float, as it does the underlying type, and `Parse` rejects one; a value object offers no `TryParsePartial` ([Parsing and formatting](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.4.0-preview.3/src/CodoMetis.TypeKit.Generators/README.md#parsing-and-formatting), [#319](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/issues/319)).
- Generators: on .NET 11, a value object can wrap `Decimal32`, `Decimal64`, `Decimal128` or `BFloat16`, with the JSON, parsing, formatting, comparison and OpenAPI schema of the type it wraps. EF Core 11 maps none of the four, and rejects a value object over one as it rejects the type ([Numbers](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.4.0-preview.3/docs/value-objects.md#numbers), [#212](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/issues/212)).
- Testing: on .NET 11, `ShouldBeCase<TCase>()` checks which case a C# 15 union holds and hands it back, so `result.ShouldBeError().ShouldBeCase<NotFound>()` needs no `switch`. A failure names both cases and never their content. The package has a `net11.0` asset for it, and its `net10.0` asset is unchanged ([CodoMetis.TypeKit.Testing](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.4.0-preview.3/src/CodoMetis.TypeKit.Testing/README.md), [#210](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/issues/210)).
- Core and Analyzers: `[UnionType]` and `[ClosedHierarchy]` ask a type parameter for a C# 15 union or a `closed` class or record, as `where` can't, and CMTK0010 fails the build at any other type argument, a type that implements `IUnion` alone and a subtype of a closed class included; the compiler decides what each type is, so the check runs where a project compiles C# 15 ([CMTK0010](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.4.0-preview.3/src/CodoMetis.TypeKit.Analyzers/README.md#cmtk0010), [#209](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/issues/209)).

### Changed

- Generators: the package now requires `Metalama.Framework` 2027.0.10-preview, the current Metalama 2027.0 preview, where 2.4.0-preview.2 required 2027.0.9-preview. A project that references `Metalama.Framework` itself moves with it ([#381](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/issues/381)).
- Generators: a union that declares a value-object marker fails with CMTK1005 naming the union, where it failed with CMTK1000 to CMTK1002 and a Metalama crash (LAMA0555, LAMA0041). A `closed` class with a marker (CMTK1022) or declared as a closed set (CMTK1014) is now named as closed ([Build errors](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.4.0-preview.3/src/CodoMetis.TypeKit.Generators/README.md#build-errors)).
- Analyzers: CMTK0008 now also warns at .NET 11's `FullJoin` whose key selectors unwrap two different value objects, `orders.FullJoin(customers, o => o.Id.Value, c => c.Id.Value, …)`, as at the other joins. In a build that treats warnings as errors, that can report code that built before ([CMTK0008](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.4.0-preview.3/src/CodoMetis.TypeKit.Analyzers/README.md#cmtk0008), [#273](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/issues/273)).
- ASP.NET Core: the README says what ASP.NET Core 11 does with value objects: `[Obsolete]` on a value-object property is `deprecated`, except in an OpenAPI 3.0 document with components; a list or an array is named after its element; `AddValidation()` checks the body around a value object, and `[StringLength]` or `[MaxLength]` on a value-object property fails every request ([Binding](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.4.0-preview.3/src/CodoMetis.TypeKit.AspNetCore/README.md#binding)).
- Core: the package has a `net11.0` asset beside `net10.0`, with the same dependencies, for the one thing that differs there: reading the case a C# 15 union holds. A `net11.0` project gets it with no change of its own.
- Analyzers: CMTK0005 now also warns where `ImmutableArray<OrderId>.Builder.Count` is set, `builder.Count = count`, which adds a default item for each one the count grows by; a constant zero, `--` and `-=` aren't reported. In a build that treats warnings as errors, that can report code that built before ([CMTK0005](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.4.0-preview.3/src/CodoMetis.TypeKit.Analyzers/README.md#cmtk0005)).
- Analyzers: CMTK0005 now also warns at `Array.Clear(ids)` and `ids.AsSpan().Clear()` on an array or span of value objects, with a message of its own: clearing puts `default` back into every slot. A constant length of zero isn't reported. In a build that treats warnings as errors, that can report code that built before ([CMTK0005](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.4.0-preview.3/src/CodoMetis.TypeKit.Analyzers/README.md#cmtk0005)).
- Analyzers: CMTK0004 now also fails the build at `Materialize` called on a generic value object written by hand, `Code<int>.Materialize(text)`, which skipped its rules unreported. It is an Error, so code that built before can fail: call `Create` there ([CMTK0004](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.4.0-preview.3/src/CodoMetis.TypeKit.Analyzers/README.md#cmtk0004), [#353](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/issues/353)).
- Analyzers: CMTK0006 now warns when a constructor sets a member only inside a lambda or a local function it doesn't call, `Complete = () => Id = id`, which runs later or never. In a build that treats warnings as errors, that can report code that built before ([CMTK0006](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.4.0-preview.3/src/CodoMetis.TypeKit.Analyzers/README.md#cmtk0006), [#352](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/issues/352)).
- Analyzers: CMTK0008 now also warns at a comparison whose arguments are named in another order, `string.Equals(comparisonType: c, a: label.Value, b: title.Value)`. In a build that treats warnings as errors, that can report code that built before ([CMTK0008](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.4.0-preview.3/src/CodoMetis.TypeKit.Analyzers/README.md#cmtk0008), [#355](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/issues/355)).
- Analyzers: CMTK0014 now also warns at `new FaultKind()`, the same zero as `new()` and `default`. In a build that treats warnings as errors, that can report code that built before ([CMTK0014](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.4.0-preview.3/src/CodoMetis.TypeKit.Analyzers/README.md#cmtk0014), [#354](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/issues/354)).

### Fixed

- ASP.NET Core: a merge-patch type that holds a patch of itself, `Patch<NodePatch>` inside `NodePatch`, crashed the process with a stack overflow while the OpenAPI document was made. It's described once below the patch, and `{}` where it repeats, as ASP.NET writes a recursive type it inlines ([What the document says](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.4.0-preview.3/src/CodoMetis.TypeKit.AspNetCore/README.md#what-the-document-says), [#365](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/issues/365)).
- Analyzers: CMTK0003 no longer fails the build at `await pending.TapAsync(log)` on a `Task<Option<T>>` you hold, as it never did for a `Task<Result<…>>` ([CMTK0003](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.4.0-preview.3/src/CodoMetis.TypeKit.Analyzers/README.md#cmtk0003), [#349](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/issues/349)).
- Analyzers: CMTK0011's fix no longer changes what `new Plugin()` builds where a constructor's parameters are all optional. It adds `public Plugin() : this(retries: 3) { }`, and offers no fix beside a `params` array or two such constructors ([CMTK0011](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.4.0-preview.3/src/CodoMetis.TypeKit.Analyzers/README.md#cmtk0011), [#350](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/issues/350)).
- Generators: a `protected internal` nested value object gets its `{TSelf}Extensions` class, internal, so `GetValue()` and `ValueOrNull()` work on it. It had none ([What is generated](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.4.0-preview.3/src/CodoMetis.TypeKit.Generators/README.md#what-is-generated), [#360](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/issues/360)).
- Generators: a closed set builds with a member declared as an escaped keyword, `@default`, and names it `default`. The build failed with LAMA0041 ([Handle every member](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.4.0-preview.3/docs/closed-sets.md#handle-every-member), [#361](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/issues/361)).
- Generators: a closed-set member created with one `new` is no longer refused with CMTK1019 for a `)` inside a raw, interpolated or UTF-8 string argument, `new("""a)b""")` ([Rules for a closed set](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.4.0-preview.3/src/CodoMetis.TypeKit.Generators/README.md#rules-for-a-closed-set), [#362](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/issues/362)).
- Generators: a value object that inherits `Create` from a base record in another project builds with an overload the generated call can't mean beside it, such as `Create(int)` over a `string`. It was refused with CMTK1011 ([Write your own members](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.4.0-preview.3/src/CodoMetis.TypeKit.Generators/README.md#write-your-own-members), [#363](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/issues/363)).
- EF Core: on EF Core 11 at compatibility level 170 (SQL Server 2025), `o.Tags.Contains(tag)` over a list of value objects answers the rows it answers in memory, for every type inside. EF writes `JSON_CONTAINS` there, which picked another path for a value object than for the type inside: over a value object wrapping a `string`, `Contains(null)` found no row. TypeKit now writes it as `o.Tags.Where(t => t == tag).Any()`, in queries and query filters. A list of a nullable struct value object, `List<OrderId?>`, is refused there, naming it ([On SQL Server](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.4.0-preview.3/src/CodoMetis.TypeKit.EntityFrameworkCore/README.md#on-sql-server), [#325](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/issues/325)).
- Generators: a value object over a union with a `string` case has no `Parse`. It parsed every text as that case, so `Parse("5")` over `union(int, string)` gave the text `"5"`, written as `"5"` where `From(5)` writes `5`.
- Generators: `From` rejects a union that holds no case, its `default`, as it rejects a null. It was written to JSON as `null`, which the value object then refused to read.
- Base: on .NET 11, a value object writes and reads a number as its wrapped type does where a resolver sets number handling on the wrapped type's contract. The serializer's number converters apply the options' number handling themselves there, so a value object over a `double` wrote `"0.25"` where its contract said to write `0.25` ([#334](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/issues/334)).
- ASP.NET Core: on .NET 11, each case of a C# 15 union is described in the OpenAPI document, a value object as its underlying type and a closed set as the enum of its names. A case was `{}`, which accepts anything, unless another endpoint had made its component ([What the document says](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.4.0-preview.3/src/CodoMetis.TypeKit.AspNetCore/README.md#what-the-document-says), [#321](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/issues/321)).
- JSON: under `WhenWritingDefault`, a record value object holding its wrapped type's default (`Points.From(0)`) was written where an `int` 0 is left out. Add `ValueObjectJsonModifiers.WhenWritingDefault` to your resolver and it's left out too ([Leaving out a default](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.4.0-preview.3/docs/json.md#leaving-out-a-default), [#324](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/issues/324)).
- Core, Testing: on .NET 11, a message that prints an error prints the case a C# 15 union holds, as it prints an enum error's member: `Slug refused the input (SlugTooLong { Length = 13 }).` from `Parse`, a JSON read and `FromKnownGood`, and `is the error SlugTooLong { Length = 13 }.` from `ShouldBeSuccess()` and `ShouldBeError(expected)`. Each printed the union's type name, which says nothing about which rule failed. A union with a `ToString()` of its own prints that ([A value object refused a value](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.4.0-preview.3/src/CodoMetis.TypeKit/README.md#a-value-object-refused-a-value), [#331](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/issues/331)).
- Generators: a base record's explicit `IEquatable<TBase>` or arithmetic operator is found when the base is in another project. It was missed there: a `HashSet` of the base held two equal value objects, a public `+` was generated beside the base's, and CMTK1023 stayed silent ([write your own members](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.4.0-preview.3/src/CodoMetis.TypeKit.Generators/README.md#write-your-own-members), [#356](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/issues/356)).
- Generators: on .NET 11, a JSON read rejects a union that holds no case, as `From` does. A converter registered for the union could hand one back, and the value object then wrote `null`, which it refused to read ([unions and closed classes](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.4.0-preview.3/src/CodoMetis.TypeKit.Generators/README.md#unions-and-closed-classes), [#357](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/issues/357)).
- Base: text the underlying type's own parser answers with `null` is rejected: `Parse` and the type converter throw the `FormatException`, and `TryParse` answers `false`. They built a value object whose `Value` was null ([when text is rejected](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.4.0-preview.3/src/CodoMetis.TypeKit.Generators/README.md#when-text-is-rejected), [#358](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/issues/358)).
- Generators: `TryParse` answers `false` for a null string over every underlying type. Over one whose span parser reads empty input it answered `true` ([when text is rejected](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.4.0-preview.3/src/CodoMetis.TypeKit.Generators/README.md#when-text-is-rejected), [#359](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/issues/359)).
- ASP.NET Core: `[FaultStatus<LookupFault>(nameof(LookupFault.Gone), 410)]` on an enum alias, `Gone = Missing`, sets the status of the member it shares a value with. The host refused to start, saying the name was no member ([a status per endpoint](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.4.0-preview.3/src/CodoMetis.TypeKit.AspNetCore/README.md#a-status-per-endpoint), [#367](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/issues/367)).
- ASP.NET Core: a nullable value object over a type described by `anyOf` or `oneOf`, such as a C# 15 union, admits null in the document where the host inlines every schema. The schema refused the `null` the endpoint wrote ([what the document says](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.4.0-preview.3/src/CodoMetis.TypeKit.AspNetCore/README.md#what-the-document-says), [#368](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/issues/368)).
- ASP.NET Core: a property with a converter of its own on a value object or a closed set is no longer described as the underlying type, which the converter doesn't write. It's left as ASP.NET writes any custom converter ([what the document says](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.4.0-preview.3/src/CodoMetis.TypeKit.AspNetCore/README.md#what-the-document-says), [#369](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/issues/369)).
- ASP.NET Core: on .NET 11 with schemas inlined, `fault` and `rule` are described on the problem only. A response type declared beside it with a problem's property names and more got them too ([a Result as a response](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.4.0-preview.3/src/CodoMetis.TypeKit.AspNetCore/README.md#a-result-as-a-response), [#370](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/issues/370)).
- EF Core: the key of an owned collection's element (`OwnsMany`) over an integer value object is generated on add, as an `int` key there is. Two elements added without an id had one key, and the second couldn't be tracked ([keys](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.4.0-preview.3/src/CodoMetis.TypeKit.EntityFrameworkCore/README.md#keys), [#348](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/issues/348)).
- EF Core: an ordering by a value object with its own `CompareTo`, boxed and reached through `LeftJoin`, `RightJoin` or .NET 11's `FullJoin`, is refused as through `Join`. The database ordered it by the stored value ([queries](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.4.0-preview.3/src/CodoMetis.TypeKit.EntityFrameworkCore/README.md#queries), [#366](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/issues/366)).
- Base: the JSON refusal of an `Option` or a `Result` over a type nested in a generic type, `Option<Scope<int>.Payload>`, is the `NotSupportedException` again. Naming the type threw `ArgumentOutOfRangeException`. A refusal now names a nested type with its containing types, `Scope<Int32>.Payload`, and so does the message of a default `Fault<A, B>` ([not wire types](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.4.0-preview.3/src/CodoMetis.TypeKit/README.md#not-wire-types), [#351](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/issues/351)).
- Serilog: `Destructure.WithTypeKit()` no longer keeps a collectible assembly from unloading. It remembered every type it was asked about for the life of the process ([#364](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/issues/364)).

## 2.4.0-preview.2 — 2026-11-30

### Fixed

- ASP.NET Core: a status a fault answers that the endpoint also declares without a body, with `Produces(401)` or a `TypedResults.Unauthorized()` among its results, gets the problem response in the OpenAPI document, with its problem types. It was kept bodiless, and on ASP.NET Core 11, which declares the typed result's status where 10 does not, an operation lost the problem type of its 401 ([#312](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/issues/312)).

## 2.4.0-preview.1 — 2026-11-30

### Added

- Generators: a plain value object that declares `IAdditionOperators`, `ISubtractionOperators`, `IMultiplyOperators`, `IDivisionOperators`, `IModulusOperators`, `IUnaryNegationOperators` or `IUnaryPlusOperators` gets their operators, `Money + Money` or `Money * 3m`, each the underlying type's own, overflow and `checked` context included; nothing without the interface, nothing on a validated value object, and an operator you wrote is kept ([Add, subtract and scale](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.4.0-preview.1/docs/value-objects.md#add-subtract-and-scale)).
- EF Core: those operators run in a query as the underlying type's arithmetic on SQLite, PostgreSQL and SQL Server, `o.Price * 2m > limit` and `o.Tax / o.Price` included ([Queries](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.4.0-preview.1/src/CodoMetis.TypeKit.EntityFrameworkCore/README.md#queries)).
- Generators: every member the generators add carries `[GeneratedMember]` from `CodoMetis.TypeKit.CompilerServices`, naming the interface member it implements, such as `IParsable<OrderId>.Parse`, so code that reads members can tell generated from hand-written without a list of names. A value object's `ToString()` doesn't carry it: Metalama can't put an attribute there.

### Changed

- Generators: the package requires Metalama 2027.0, a preview until Metalama releases it (`2027.0.9-preview`), where 2.3.x requires 2026.1.30. So 2.4.0 is a preview until then, and isn't for production. A project that references `Metalama.Framework` 2026.1 itself fails to restore with NU1605: raise that reference, or stay on 2.3.x.
- EF Core: the package has a `net11.0` asset that requires `Microsoft.EntityFrameworkCore.Relational` 11.0.0, where `net10.0` still requires 10.0.12. So a `net11.0` project gets EF Core 11, and its provider has to be 11 too: raise it, or stay on 2.3.x with EF Core 10. NuGet tells you only sometimes. A project that references `Microsoft.EntityFrameworkCore` or `Microsoft.EntityFrameworkCore.Relational` 10 itself fails to restore with NU1605, and one on Npgsql's 10 provider with NU1107. One that references only `Microsoft.EntityFrameworkCore.Sqlite` or `.SqlServer` 10 restores and builds, and throws when it first uses the provider (`MissingMethodException`, `TypeLoadException`). On EF Core 11, SQL Server's HiLo isn't chosen for a key over `ulong` until you clear the generator factory on it ([Keys](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.4.0-preview.1/src/CodoMetis.TypeKit.EntityFrameworkCore/README.md#keys)).
- ASP.NET Core: the package has a `net11.0` asset that requires `Microsoft.AspNetCore.OpenApi` 11.0.0, where `net10.0` still requires 10.0.12. A `net11.0` project that references the 10 line itself fails to restore with NU1605: raise that reference, or stay on 2.3.x with the 10 line.
- Packages: the public surface is checked against 2.3.1's, so nothing 2.3.1 ships is removed or changed in 2.4.0.
- Analyzers: CMTK0005 now also warns at `CollectionsMarshal.SetCount(ids, count)` on a `List<OrderId>`, which makes room for `count` items without putting one there, as `new OrderId[count]` does; a constant count of zero isn't reported. In a build that treats warnings as errors, that can report code that built before ([CMTK0005](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.4.0-preview.1/src/CodoMetis.TypeKit.Analyzers/README.md#cmtk0005)).
- Analyzers: CMTK0009 now warns at `LeftJoin`, `RightJoin` and .NET 11's `FullJoin` whose side with no match is a value object, `Result` or `[RequireCustomInitialization]` struct, which the join fills with `default`; the message names an `Option` of each element, or a nullable projection in a query. In a build that treats warnings as errors, that can report code that built before ([CMTK0009](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.4.0-preview.1/src/CodoMetis.TypeKit.Analyzers/README.md#cmtk0009)).
- Core: on .NET 11 System.Text.Json refuses an `Option`, a `Result` or a fault as a dictionary key itself, before TypeKit's converter is asked, so the `NotSupportedException` is the serializer's own sentence, without the link; nothing is written or read either way ([Option or Result in JSON](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.4.0-preview.1/src/CodoMetis.TypeKit/README.md#option-or-result-in-json)).

- Generators: a property, field or nested type you wrote with the name of a generated member, on the value object, a closed set or a base of either, such as `public static int Parse => 1`, now fails with CMTK1011 naming it, where it failed with a Metalama error (LAMA0506, LAMA0531) that named nothing you wrote. So does a closed set's own method named as a generated property, such as `Name()` ([Write your own members](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.4.0-preview.1/src/CodoMetis.TypeKit.Generators/README.md#write-your-own-members)).

### Fixed

- Generators: a web project builds where the .NET 11 SDK is the only SDK installed, and with `Microsoft.AspNetCore.OpenApi` 11 on any machine. 2.3.x fails both with LAMA0625, and a .NET 10 SDK beside the .NET 11 SDK helps only without OpenAPI 11. To stay on 2.3.x, put `PrivateAssets="all"` on your domain project's reference to the generators, or reference `Metalama.Framework` 2027 beside them; with OpenAPI 11, move to 2.4.0 ([LAMA0625 in a web project](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.4.0-preview.1/src/CodoMetis.TypeKit.Generators/README.md#lama0625-in-a-web-project), [#275](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/issues/275)).
- EF Core: on EF Core 11, a key over `ulong` that is a member of a complex type, `HasKey(o => o.Identity.Id)`, gets its temporary value at `Add` as a plain `ulong` key there does. It threw `OverflowException` on SQL Server and PostgreSQL ([#303](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/issues/303)).
- EF Core: on EF Core 11 the package threw `MissingMethodException` for the first value object EF mapped, because EF Core 11 removed a constructor it called. The `net11.0` asset is built against EF Core 11, and there a default key over `ulong` gets its temporary value in a `--nativeaot` compiled model and with `ValueObjectConverter` named by hand too ([#285](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/issues/285)).
- ASP.NET Core: with `Microsoft.AspNetCore.OpenApi` 11 the OpenAPI document answered 500, a `MissingMethodException` from the fault responses, because `Microsoft.OpenApi` 3 changed the type of a response's content. The `net11.0` asset is built against it ([#286](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/issues/286)).
- ASP.NET Core: on ASP.NET Core 11, an endpoint that declares `ProblemDetails` and another type for one status a fault answers, such as `.Produces<ProblemDetails>(404).Produces<Order>(404)`, gets `fault` and `rule` described on the problem alone. ASP.NET Core 11 writes the two as an `anyOf`, and the two members were put on the `anyOf` itself ([#299](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/issues/299)).
- EF Core: a value object over a `Guid` or a `string` that is declared generated and is no key, `ValueGeneratedOnUpdate()` or `ValueGeneratedOnAdd()` on a column a trigger fills, is no longer given a Guid at insert. It is left as the plain property is: EF generates a value only for a key ([#288](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/issues/288)).
- Generators: a value object, a closed set or a fault set is a case of a C# 15 union for System.Text.Json under reflection too, as under a source-generated context. On .NET 11 writing one threw `JsonException`, because the generators marked your type `[CompilerGenerated]`; now only the members they add carry it, and the attribute is yours to write ([#296](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/issues/296)).
- Generators: an overload that differs from a generated member only by a nullable value type, such as a base record's `TryFrom(int?)` over an `int` or a closed set's `Parse(string, bool?)`, a base record's method named as a generated property, such as `MinValue()`, and an overload of a private entry point are kept beside the generated member, where the build failed with CMTK1011 ([Write your own members](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.4.0-preview.1/src/CodoMetis.TypeKit.Generators/README.md#write-your-own-members)).
- EF Core: a query that uses an arithmetic or bitwise operator a value object declares by hand, `&&` and `||` included, throws, naming the value object, where the database ran its own arithmetic and skipped the operator; a query filter fails when the model is built ([Queries](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.4.0-preview.1/src/CodoMetis.TypeKit.EntityFrameworkCore/README.md#queries)).
- EF Core: on EF Core 11, `HasKey(o => o.Id.Value)` or `HasIndex(o => o.Code.Value)` over a value object now stops the model when it is built, naming the property and the fix, `HasKey(o => o.Id)`. EF Core 11 reads that path as a key or an index inside a complex type, and stored the value object as one, in a column `Id_Value`, without a word ([Keys](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.4.0-preview.1/src/CodoMetis.TypeKit.EntityFrameworkCore/README.md#keys), [#301](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/issues/301)).

## 2.3.1 — 2026-10-31

### Changed

- Packages: the public surface is checked against 2.3.0's, so nothing 2.3.0 ships is removed or changed in 2.3.1.
- Analyzers: CMTK0005 and CMTK0006 now warn for a type parameter bound by a value object beside `new()`, as in `where T : IValue<int>, new()`, which CMTK0001 already reported: `new T[n]` and a `T` field nothing sets. In a build that treats warnings as errors, that can report code that built before ([CMTK0005](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.3.1/src/CodoMetis.TypeKit.Analyzers/README.md#cmtk0005)).
- Generators: a generated member you wrote where a value object reaches it now fails the build (CMTK1011, CMTK1008 for comparison), so your build can fail when you upgrade: an explicit implementation such as `IFormattable.ToString` in an interface a value object or closed set implements, one in a base record from another project, a base record's public `MinValue` or `MaxValue`, which stood in for the generated one, and a base record's `Create` beside your own. Remove it, don't implement that interface, or declare the marker on the value object itself. A base record's public `Value`, `Parse`, `ToString(string?, IFormatProvider?)` and the like, and `IConvertible` through an interface, now fail with a CMTK error rather than a Metalama crash ([Write your own members](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.3.1/src/CodoMetis.TypeKit.Generators/README.md#write-your-own-members)).
- Generators: an `Equals` a value object declares for one of its base records' types, such as `Equals(DeepBase?)`, now fails the build (CMTK1011), so your build can fail when you upgrade. A `HashSet<DeepBase>` compared by it while `==` compared the underlying value; normalise values in `Create` instead ([Equality](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.3.1/src/CodoMetis.TypeKit.Generators/README.md#equality)).
- Generators: a `CompareTo(TSelf)`, `CompareTo(object)`, `TryFrom` or `Revalidate` a value object inherits from a base record now fails the build (CMTK1008, CMTK1011), so your build can fail when you upgrade. It stood in for the generated member: an inherited `CompareTo` made `<` overflow the stack and an EF Core query order by the column, and an inherited `TryFrom` need not run `Create`. Declare it on the value object ([Write your own members](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.3.1/src/CodoMetis.TypeKit.Generators/README.md#write-your-own-members)).
- Generators: a closed set over a base class that declares a member the generators add now fails the build with CMTK1011 naming it, where it failed with a Metalama error that named nothing you wrote: its `Parse`, `TryParse`, `Match` or `All`, and an `IParsable<TSelf>` it implements. A base class's `ToString()` that isn't sealed now fails the build too (CMTK1011), so your build can fail when you upgrade: the generated `ToString()` replaced it without a word. Declare `ToString()` in the set, or seal the base's, which is then kept ([Closed sets](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.3.1/src/CodoMetis.TypeKit.Generators/README.md#closed-sets)).
- Generators: `IValueObject<TSelf, T>`, `IValueObjectMaterializer<TSelf, T>` or `IPlainValueObject<TSelf, T>` declared through an interface of yours, such as an `IEntityId<TSelf> : IValueObject<TSelf, Guid>`, or by a base record now fails with CMTK1011 naming that interface, where it failed with a Metalama error (LAMA0512) that named nothing you wrote. To constrain generic code, use `IValueObject<TSelf, T>` itself ([Write your own members](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.3.1/src/CodoMetis.TypeKit.Generators/README.md#write-your-own-members)).
- EF Core: `Min`, `Max`, `Order`, `OrderDescending` or `OrderBy(x => x)` over a value object with its own `CompareTo`, cast to `object` first, as in `Select(o => (object)o.Priority).Max()`, or read back through `??`, a member of a projection, a grouping's key, a join or a subquery's `First()`, as in `Select(o => new { Key = (object)o.Priority }).OrderBy(a => a.Key)`, now throws as the same query without the cast does. EF dropped the cast and answered the column's order, the opposite of memory's for a descending `CompareTo` ([Queries](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.3.1/src/CodoMetis.TypeKit.EntityFrameworkCore/README.md#queries)).
- Analyzers: CMTK0006 now warns when a constructor sets a member only on another object it creates, `new Order(...) { Id = id }` or `other with { Id = id }`, which it took as setting its own. In a build that treats warnings as errors, that can report code that built before ([CMTK0006](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.3.1/src/CodoMetis.TypeKit.Analyzers/README.md#cmtk0006)).
- EF Core: a query filter that orders values your context holds without a lambda, as in `HasQueryFilter(o => o.Priority == Limits.Max())`, builds again; EF works it out in memory by your `CompareTo`. With a lambda, EF orders those values in the database, and the filter still fails ([Queries](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.3.1/src/CodoMetis.TypeKit.EntityFrameworkCore/README.md#queries)).
- Analyzers: CMTK0005 now also warns at `Array.CreateInstance(typeof(OrderId), n)`, `Array.CreateInstanceFromArrayType(typeof(OrderId[]), n)` and `ArrayPool<OrderId>.Rent(n)`, which create default slots as `new OrderId[n]` does. In a build that treats warnings as errors, that can report code that built before ([CMTK0005](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.3.1/src/CodoMetis.TypeKit.Analyzers/README.md#cmtk0005)).
- Generators: an overload of a generated member that C# tells apart by its type parameters, or by a parameter that is `ref`, `in` or `out` where the generated one's isn't (or the other way round), is now kept beside the generated member, on a value object, a closed set or a base of either, where the build failed with CMTK1011: a `Parse<TFormat>(string, IFormatProvider?)`, a `From(in int)`, a `TryParse` whose last parameter isn't `out` ([Write your own members](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.3.1/src/CodoMetis.TypeKit.Generators/README.md#write-your-own-members)).
- Generators: a generic `ToString<TFormat>()`, or a generic or by-`in` `CompareTo(TSelf)`, is no longer taken for the one you may write: a value object printed what a record prints (`Level { Value = 3 }`), a closed set its type name, and the ordering was marked hand-written, so EF Core refused to order by it. A generic or by-reference overload of `TryFrom`, `Revalidate`, `CompareTo(object)`, `Equals`, `GetHashCode` or `PrintMembers` is kept beside the generated member, where the build failed with CMTK1011 or CMTK1008 ([Write your own members](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.3.1/src/CodoMetis.TypeKit.Generators/README.md#write-your-own-members)).
- Generators: a member of a base record or of a closed set's base class that the type can't see, a `private` one such as a `private const int MaxValue`, doesn't count as its own: it stands in for no generated member, so the checks above leave it alone and the type is generated as in 2.3.0 ([Write your own members](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.3.1/src/CodoMetis.TypeKit.Generators/README.md#write-your-own-members)).

### Fixed

- Analyzers: CMTK0005 no longer reports an array with a constant zero in any one dimension, such as `new OrderId[0, count]`, or a zero written as `0L` or, in a `stackalloc`, `(byte)0`: neither holds an element ([CMTK0005](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.3.1/src/CodoMetis.TypeKit.Analyzers/README.md#cmtk0005)).
- Analyzers: CMTK0006 no longer reports an explicit interface implementation that every constructor assigns through a cast, `((IHasId)this).Id = id` ([CMTK0006](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.3.1/src/CodoMetis.TypeKit.Analyzers/README.md#cmtk0006)).
- OpenAPI: each element of a list, an array or a dictionary of `Patch<T>` is described as a patch property is, the argument's schema admitting null, where it admitted anything. A nullable `Patch<T>?` is its argument's schema admitting null, where it was an empty required component; System.Text.Json reads a null there as a `null` patch, as it reads a property left out ([Use it in an endpoint and in the document](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.3.1/docs/merge-patches.md#use-it-in-an-endpoint-and-in-the-document)).

## 2.3.0 — 2026-10-29

### Added

- AspNetCore: `FaultResponse.WithoutFaultName()` answers a member without naming it: no `fault`, no `rule` and no member description in the problem, so two causes on one status look alike; the document says that status names no fault, and `IFaultFeature.NameWithheld` tells the host ([Faults a client must not tell apart](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.3.0/src/CodoMetis.TypeKit.AspNetCore/README.md#faults-a-client-must-not-tell-apart)).
- `Result.CatchAsync` takes a call that returns a `ValueTask`, `stream.ReadAsync(buffer)` without `.AsTask()`; an `async` lambda binds as before ([An exception as an outcome](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.3.0/docs/result.md#an-exception-as-an-outcome)).
- `TraverseAsync` on `Option<T>` and `Patch<T>`: an asynchronous check of an optional input or a patch field, with a token form; nothing is called without a value ([Collect many results](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.3.0/docs/result.md#collect-many-results)).
- `Choose()`, `Choose(selector)`, `SequenceAsync` and `TraverseAsync` read an `IAsyncEnumerable<T>`, in order and without a list first; the token reaches the stream, nothing is read after the first error, and the enumerator is disposed however they stop ([Chain steps](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.3.0/src/CodoMetis.TypeKit/README.md#chain-steps)).
- `Fault<TFault>.Cause`: `Fault.Of(reason, detail, exception)` keeps the exception underneath for your log; equality and `ToString()` leave it out, and `ToHttpResult()` hands it to the host as `IFaultFeature.Cause` and `FaultProblem<TFault>.Cause`, never into the problem ([What failed underneath](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.3.0/src/CodoMetis.TypeKit.AspNetCore/README.md#what-failed-underneath)).
- Testing: every assertion works on a `Task` or `ValueTask` of what it checks, `await service.FindAsync(id).ShouldBeSome()`; a task that throws fails the test with its own exception, and an assertion left without `await` is reported (CMTK0003): through `ConfigureAwait` or `WaitAsync`, in a branch of a `?:`, `??` or `switch`, and handed to `Task.WhenAll`, `Task.Run` or `Task.WhenEach` and dropped, or to `Task.WhenAny` or `Task.WaitAny`, nested at any depth, or awaited in an `async` lambda whose `catch` throws again or can't catch it ([CodoMetis.TypeKit.Testing](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.3.0/src/CodoMetis.TypeKit.Testing/README.md)).
- OpenAPI: `AddTypeKit(typeKit => typeKit.InlineValueObjects = true)` describes every value object in place by its underlying type's schema, in every position and in OpenAPI 3.1, 3.0 and 2.0, with no component of its own; closed sets keep theirs, and without the setting the document is unchanged ([Describe value objects as plain types](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.3.0/docs/aspnet-core.md#describe-value-objects-as-plain-types)).
- Analyzers: CMTK0009 warns at `FirstOrNone`, `SingleOrNone` or `FirstOrError` on a query given a `Func` variable or a method group, which binds to the `IEnumerable<T>` overload and reads every row; a lambda at the call or an `Expression` stays silent ([A condition that reads every row](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.3.0/src/CodoMetis.TypeKit.Analyzers/README.md#a-condition-that-reads-every-row)).
- Docs: the guides, the package READMEs, the changelog and the API of every run-time package as one site with a menu and search, built from the latest release ([caffeinatedcoder.github.io/CodoMetis.TypeKit](https://caffeinatedcoder.github.io/CodoMetis.TypeKit/)).
- Analyzers: a validated value object without `Create` gets a code fix, **Add Create**, that writes a `Create` accepting every value, ready for your rules ([Add Create](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.3.0/src/CodoMetis.TypeKit.Analyzers/README.md#add-create)).
- Docs: a walkthrough follows one orders service from request to response, saying what changes at each boundary; the service is a sample that CI builds from the packages and runs, and the answers the page states are checked against it ([Walkthrough](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.3.0/docs/walkthrough.md)).
- Docs: the root README and the Generators README show, folded, the code the generators write for `OrderId`, `Email` and a closed set; a test holds each block to what the build emits ([Declare a value object](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.3.0/src/CodoMetis.TypeKit.Generators/README.md#declare-a-value-object)).
- EF Core: queries, keys and round trips are tested on a real SQL Server, and the README says what differs there from memory: text compared ignoring case, Guids sorted by their last group, `decimal(18,2)` by default, a `TimeSpan` under a day, `Greatest` from compatibility level 160 ([On SQL Server](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.3.0/src/CodoMetis.TypeKit.EntityFrameworkCore/README.md#on-sql-server)).

### Changed

- Analyzers: CMTK0003 now reports four forms that code built on 2.2.0 can contain, so your build can fail with it when you upgrade. They are a `Task.WhenAny` of `Result` tasks you don't hold (dropped, awaited, waited for or returned as a plain `Task`), a dropped `Task.WhenEach` of them, `Wait()` on a `?:`, `??` or `switch` of them, and an array of them written in a `Task.WaitAll` or `Task.WaitAny` call. Each one loses results that nobody reads: handle them, or discard them with `_ =`. An awaited `Task.WhenAny` of tasks you hold is no longer reported ([What a new version may change](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.3.0/src/CodoMetis.TypeKit.Analyzers/README.md#configuration)).
- EF Core: a default value-object key over `ulong` gets a temporary value at `Add`, as a plain `ulong` key does, where it threw `OverflowException` on SQL Server and PostgreSQL; a `char` key configured `ValueGeneratedOnAdd()` gets a temporary `char` on SQL Server, not a character of a GUID string. HiLo and your own generator still come first. A compiled model made with `--nativeaot`, and a key you configure with `ValueObjectConverter` yourself, still throw ([Keys](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.3.0/src/CodoMetis.TypeKit.EntityFrameworkCore/README.md#keys)).
- Packages: nuget.org's Release Notes tab and Visual Studio's Updates tab show the version's section of this changelog, as plain text, where they showed a link to the file.
- Changelog: a released version's links name its tag, `blob/v2.2.0/`, so its notes open the pages as they were released, not as they read on `main` today.
- Comparison: SuperStrong.Types 1.0.0 joins the value-object table, Thinktecture.Runtime.Extensions is compared at 10.6.0 and LanguageExt at 5.0.0-beta-78, and the page's facts are re-read before every release ([How it compares](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.3.0/docs/comparison.md)).
- README: introduces TypeKit by example, a one-line `OrderId`, a validated `Email`, an `Option` lookup and a `Result` chain, and thanks Vogen, which inspired the value objects; every README says what Metalama is where it first names it ([CodoMetis.TypeKit](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.3.0/README.md#what-you-get)).

### Fixed

- Generators: the aspects keep no compilation objects in static fields, which in an IDE that keeps Metalama's process across edits held every earlier compilation in memory.
- Generators: a generated `TryParse(string?, IFormatProvider?, out)` ends at its `return`; the unreachable statements after it are gone from the woven code ([Reading the generated code](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.3.0/src/CodoMetis.TypeKit.Generators/README.md#reading-the-generated-code)).

## 2.2.0 — 2026-10-18

### Fixed

- Generators: a value object over `string` implements `ISpanParsable`, as `string` does, and its span `Parse` runs `Create` as `Parse` does; a span `Parse` you wrote on one now fails the build (CMTK1011) ([What is generated](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.2.0/src/CodoMetis.TypeKit.Generators/README.md#what-is-generated)).
- EF Core: a query or a query filter that orders a value object with its own `CompareTo` through `EF.Functions.Greatest` or `Least`, or through a row-value comparison such as Npgsql's `EF.Functions.GreaterThan((o.Priority, o.Id), (priority, id))`, is refused and names the value object, where it used to order by the column ([Queries](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.2.0/src/CodoMetis.TypeKit.EntityFrameworkCore/README.md#queries)).
- OpenAPI: a route, query or header parameter of a type a converter describes, such as a `decimal` under `DecimalStringJsonConverter`, is what ASP.NET writes without the converter: an OpenAPI 2.0 document builds, and a nullable one no longer admits `null` ([Parameters aren't JSON](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.2.0/src/CodoMetis.TypeKit.AspNetCore/README.md#what-the-document-says)).
- OpenAPI: a query or header array of a type a converter describes, such as `decimal[]` or `decimal?[]` under `DecimalStringJsonConverter`, keeps its `items`, which are what ASP.NET writes for the element without the converter ([Parameters aren't JSON](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.2.0/src/CodoMetis.TypeKit.AspNetCore/README.md#what-the-document-says)).
- OpenAPI: a value object over a type a converter describes, such as `Money : IValue<decimal>` under `DecimalStringJsonConverter`, is what ASP.NET writes for the underlying type without the converter as a route, query, header or form parameter and as a query or header array's items, no longer its JSON spelling; where value objects are components, such a parameter is written in place ([Parameters aren't JSON](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.2.0/src/CodoMetis.TypeKit.AspNetCore/README.md#what-the-document-says)).
- OpenAPI: the default of a parameter of a type a converter describes, or of a value object over one, such as `[DefaultValue(typeof(decimal), "1.5")]` under `DecimalStringJsonConverter`, is written as ASP.NET writes it without the converter, `1.5`, not `"1.5"` ([Parameters aren't JSON](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.2.0/src/CodoMetis.TypeKit.AspNetCore/README.md#what-the-document-says)).
- OpenAPI: a non-abstract `[JsonPolymorphic]` base's own branch (`{Base}Base`) describes its value objects, patches, closed sets and described types as the derived types' branches do, where it had `{}` and a list without `items`, in OpenAPI 3.1, 3.0 and 2.0 ([What the document says](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.2.0/src/CodoMetis.TypeKit.AspNetCore/README.md#what-the-document-says)).
- OpenAPI: a list or dictionary of a nullable value object whose converter a described one replaces, such as `List<Amount?>` under a converter that writes cents, admits `null` in its elements where value objects are components ([A described type](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.2.0/src/CodoMetis.TypeKit.AspNetCore/README.md#what-the-document-says)).
- OpenAPI: a nullable value-object property where value objects are components is the component or `null` wherever the underlying type's property admits `null`: get-only, a field, typed by a type parameter, under `[MaybeNull]` or `[DisallowNull]`, or without nullable annotations, where it was the bare reference; under OpenAPI 2.0 it's ASP.NET's `x-nullable` without the reference there too, as a settable one already was ([What the document says](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.2.0/src/CodoMetis.TypeKit.AspNetCore/README.md#what-the-document-says)).
- OpenAPI: a nullable value object is its wrapped type at the same nullability in every position: an MVC `[FromBody] Quantity?` admits `null` inside its schema as `int?` does, and, where value objects are inlined, a query, header or form parameter no longer admits `null`, nor does a body, response or element of a nullable struct over `string` or `Uri` ([What the document says](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.2.0/src/CodoMetis.TypeKit.AspNetCore/README.md#what-the-document-says)).
- OpenAPI: a nullable value object over an enum written by name lists `null` among its values as a route, query, header or form parameter, as the enum's own `DayOfWeek?` does; where value objects alone are inlined, a nullable one over an enum no longer puts a second null-or inside a body's or a response's, and as an element or a dictionary value keeps its type in OpenAPI 2.0 ([What the document says](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.2.0/src/CodoMetis.TypeKit.AspNetCore/README.md#what-the-document-says)).
- OpenAPI: a problem response an endpoint declares as `application/json`, such as `Produces<ProblemDetails>(404)` or `[ProducesResponseType<ProblemDetails>(404)]`, describes `fault` and `rule` and names its problem types, and keeps its media type; so does one of a type derived from `ProblemDetails`, such as `ProducesValidationProblem(404)` ([A Result as a response](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.2.0/src/CodoMetis.TypeKit.AspNetCore/README.md#a-result-as-a-response)).
- EF Core: a key over a `Guid` or a `string` configured `ValueGeneratedOnAdd()` is generated as the plain key is, not as a random Guid: a version 7 Guid, or its text, on PostgreSQL, and a Guid sequential in SQL Server's order there ([Keys](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.2.0/src/CodoMetis.TypeKit.EntityFrameworkCore/README.md#keys)).

## 2.1.0 — 2026-10-15

Still `net10.0` and Metalama 2026.1. What builds or runs differently, and what to write instead:
[Migrating from 2.0 to 2.1](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/250f11ae0a838e3ad68e3c7cce091028b504ea25/docs/migrating-to-2-1.md).

### Added

- **Decimals in one spelling**: `DecimalNumberJsonConverter` and `DecimalStringJsonConverter` write the smallest scale, keys included, and read either token ([JSON](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.1.0/docs/json.md#decimals-in-one-spelling)).
- **Converters that say what they write**: `IDescribedJsonConverter` and `JsonSchemaDescriptions`; the schema exporter (`DescribedJsonSchema`) and `AddTypeKit()` describe them everywhere ([JSON](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.1.0/docs/json.md#describing-what-a-converter-writes)).
- **The rule that refused**: `Fault.Of(reason).WithRule(member)` names an enum's or a closed set's member, written as the problem's `rule` and on `IFaultFeature` ([The rule that refused](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.1.0/src/CodoMetis.TypeKit.AspNetCore/README.md#the-rule-that-refused)).
- **`FaultKind.PreconditionFailed`** (412) and **`FaultKind.Malformed`** (400), answered with no mapping ([closed sets as faults](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.1.0/src/CodoMetis.TypeKit.AspNetCore/README.md#a-closed-set-as-the-fault-type)).
- **CMTK0014** (Warning): a `FaultKind` or `ConstructorAccessibility` that names no member, such as `(FaultKind)9` or `default` ([CMTK0014](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.1.0/src/CodoMetis.TypeKit.Analyzers/README.md#cmtk0014)).
- **`AsOptionalText()`/`AsOptionalIdentifier()`**: a blank is no text, a hidden character still `Hidden` ([Written text](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.1.0/docs/text.md#required-and-optional)).
- **Faults of several types**: `Fault<T1, T2>` and `Fault<T1, T2, T3>`, each answered as its type is mapped ([Faults of several types](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.1.0/src/CodoMetis.TypeKit.AspNetCore/README.md#faults-of-several-types)).
- **`WithoutFaults`** and `[WithoutFaults<T>]`: a route leaves out of its document the members it never answers with, and reporting one throws ([Leaving out what a route cannot answer](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.1.0/src/CodoMetis.TypeKit.AspNetCore/README.md#leaving-out-what-a-route-cannot-answer)).
- **CMTK1023** (Warning): a base record's `Equals`, `GetHashCode` or `IEquatable`, which the value object's equality no longer calls ([Build errors](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.1.0/src/CodoMetis.TypeKit.Generators/README.md#build-errors)).
- **`[Interface]`, `[Unsealed]`, `[ValueObject]`, `[ClosedSet]`, `[FlagsEnum]`, `[ReadOnlyStruct]`** (CMTK0010): six more kinds a type argument can be required to be ([Type constraints](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.1.0/docs/type-constraints.md#the-kind-of-a-type-argument)).
- **CMTK0010 at the methods the compiler calls for you**: a `foreach`'s `GetEnumerator`, an `await`'s `GetAwaiter`, a `Deconstruct`, and a collection expression's `Add` or builder, for every attribute but 2.0's four ([Type constraints](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.1.0/docs/type-constraints.md)).
- **`[Distinct]` and `[Unrelated]`** (CMTK0010): two type arguments that must differ, or must not derive from, implement or box to each other ([Type constraints](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.1.0/docs/type-constraints.md#two-parameters-apart)).
- **One mapping for every fault set**: `AddFaultResponses()` by kind, or `AddFaultResponses(fault => …)` over `IFault`, for each set with no mapping of its own ([Every fault set at once](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.1.0/src/CodoMetis.TypeKit.AspNetCore/README.md#every-fault-set-at-once)).
- **Testing: `ShouldHold(reason)`** on `Fault<T1, T2>` and `Fault<T1, T2, T3>` hands back the fault it holds ([CodoMetis.TypeKit.Testing](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.1.0/src/CodoMetis.TypeKit.Testing/README.md)).

### Changed

- The OpenAPI problem schema describes `rule` beside `fault`: regenerate clients.
- A host whose endpoint answers two fault types that write one fault name logs a warning at startup naming both; 3.0.0 refuses it ([Faults of several types](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.1.0/src/CodoMetis.TypeKit.AspNetCore/README.md#faults-of-several-types)).
- The new attributes in the `CodoMetis.TypeKit` namespace (`[ValueObject]`, `[Interface]`, …) can be ambiguous beside another library's of the same name (CS0104): qualify or alias one.
- OpenAPI: in a host with controllers, a document whose MVC and minimal-API JSON options write a type differently is refused, naming what differs ([OpenAPI](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.1.0/src/CodoMetis.TypeKit.AspNetCore/README.md#what-the-document-says)).

### Fixed

- OpenAPI: a value object or closed set the JSON options write with a converter of their own is described as that converter says, or as ASP.NET writes it, not as its wrapped type ([OpenAPI](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.1.0/src/CodoMetis.TypeKit.AspNetCore/README.md#what-the-document-says)).
- OpenAPI: a `Patch<T>` the serializer requires stays `required`; under `RespectRequiredConstructorParameters`, declare patches as `init` properties ([Merge patches](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.1.0/docs/merge-patches.md#required-constructor-parameters)).
- OpenAPI: a `WithFaultStatus` on the builder `MapControllers()` returns reaches the document, as it reached the response.
- OpenAPI: a problem response an endpoint declares itself (`ProducesProblem`, `[ProducesResponseType]`) describes `fault`, and names its problem types.
- OpenAPI: an operation with fault responses lists every status ascending, the ones its endpoint declares itself among them; where an endpoint declares its own, the document's response order changes, so update snapshot tests.
- Over a base record, a value object's equality is its wrapped value's, in a collection of the base too, whatever equality the base declares.
- Under `ReferenceHandler.Preserve`, a value object over a type that could hold an `$id` throws `NotSupportedException` instead of writing a duplicate `$id` ([JSON](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.1.0/src/CodoMetis.TypeKit.Generators/README.md#json)).
- A wrapped type's `Parse` whose result can't be assigned to it, or that takes its text by `ref`, or an abstract class's string constructor, no longer breaks the build; the value object has no parsing.
- A value object over a NodaTime type parses after MVC bound a plain one first; it threw `TypeInitializationException` for the rest of the process.
- OpenAPI: an MVC action binding a complex type from the route under a name of its own (`[FromRoute(Name = "id")]`) no longer fails the whole document with `AddTypeKit()`.

## 2.0.0 — 2026-10-14

Still `net10.0` and Metalama 2026.1. What builds or runs differently, and what to write instead:
[Migrating from 1.5 to 2.0](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/v2.0.0/docs/migrating-to-2.md).

### Breaking

- CMTK0003, a dropped `Result` or `Option`, is an Error, and reports more forms (`Wait()`, loops that never read, `??`, tuples).
- `FirstOrNone`/`FirstOrError` on an `IQueryable` run in the query (a `Func` variable still reads every row); `LastOrNone`/`LastOrError` on a query no longer compile.
- CMTK1022 refuses an abstract value object; CMTK1005 refuses one over `object` or `System.Enum`, or named as a generated member.
- A generated `TryParse` lets an exception from `Create` through instead of answering `false`.
- EF Core refuses `.Value` on a column with the application's own converter, and ordering by a hand-written `CompareTo`, in queries and query filters.
- EF Core: value-object keys over `sbyte`, `ushort`, `uint` and `ulong` are generated as EF generates the plain type, so a migration may alter the column.
- OpenAPI: a component name claimed by two types throws.
- Async combinators throw `ArgumentNullException` for a delegate that returns no task.
- `FaultProblem<TFault>` takes any `notnull` fault type.

### Added

- **Closed sets** (`IClosedSet<TSelf>`): a fixed set of named instances with `Match`, `Parse`, JSON, EF Core, OpenAPI and Serilog support; CMTK1013 to CMTK1021 refuse what cannot be generated.
- **Fault responses a client can act on**: `Fault<TFault>`, fault sets with a kind per member, `FaultResponse`, `WithFaultStatus`/`[FaultStatus<T>]` per endpoint, group or controller, `ToHttpResult(success)` and `IFaultFeature`.
- **`Patch<T>`**: a JSON Merge Patch field (absent, null or a value; `T` is `notnull`, so `Patch<string>` is a clearable string), with `Map`, `Traverse`, OpenAPI and test assertions.
- **`Result.Catch`/`CatchAsync`**: an exception as a result; a cancellation passes through, a timeout is the error.
- **Text guards**: `AsText()` and `AsIdentifier()` trim, compose to NFC (`AsText`) and refuse invisible characters.
- **Type constraints**: `[Abstract]`, `[Sealed]`, `[Record]`, `[Concrete]` (CMTK0010) and `[RequireParameterlessConstructor]` (CMTK0011, with a code fix).
- **CMTK0012**: a closed set's `Match` called by position, with a code fix.
- **CMTK0013**: a closed set's member written outside its declaration, after it was named.
- **`Option`**: async steps and `Task<Option<T>>` continuations, `SingleOrNone`, `ElementAtOrNone`, `Choose`, `Transpose`, `Traverse`; EF Core's `FirstOrNoneAsync` and `SingleOrNoneAsync`.
- **`TraverseAsync`** on a sequence: one at a time, cancellable.
- **Docs**: topic pages under `docs/`, every code block compiled.

### Changed

- The OpenAPI problem schema describes `fault`: regenerate clients.
- CMTK0003 no longer reports a chain of taps on a result the caller holds.
- EF Core: a `char` key stays the application's to assign; a default `ulong` key throws `OverflowException` at `Add` (use `ValueGeneratedNever()`).
- Testing failures name a nested type with its containing types.
- `CodoMetis.TypeKit.Generators` depends on `Metalama.Framework` 2026.1.30 or later (was 2026.1.29).

### Fixed

- A value object marked `[Obsolete(error: true)]` builds.
- A default value object over a reference type formats as `""` instead of throwing.
- Where the host inlines enums, a nullable value object over one admits null in the OpenAPI document.

## 1.5.1 — 2026-10-11

### Fixed

- **`CodoMetis.TypeKit.AspNetCore`**: a value object bound as a route, query or header parameter is
  described as ASP.NET describes a parameter of the wrapped type. ASP.NET uses a type's own schema there
  only for a primitive, an enum, `DateTime`, `DateTimeOffset`, `DateOnly`, `TimeOnly`, `TimeSpan`,
  `decimal`, `Guid` and `Uri`, and `string` for any other parsable type. `AddTypeKit()` used the wrapped
  type's JSON schema regardless, so a value object over a type with a JSON converter of its own, such as
  a CodoMetis.ValueRanges `DateRange`, was the empty schema `{}` as a parameter, where a `DateRange`
  parameter is `string`. Request and response bodies are unchanged.

## 1.5.0 — 2026-10-11

### Added

- **`CodoMetis.TypeKit.AspNetCore`**: a `Result` as an HTTP response. `result.ToHttpResult()` answers a
  success with `200 OK` and its value (`204 No Content` for a `Result<TError>`) and a fault with RFC 9457
  problem details, whose status the host maps per fault type with
  `services.AddFaultResponses<TFault>(fault => …)` and whose `fault` member names the fault. The fault
  type is an enum the domain declares; only the host references ASP.NET. The return type is ASP.NET's
  own `Results<Ok<T>, FaultProblem<TFault>>`, in minimal APIs and MVC, and `AddTypeKit()` lists a
  problem response for every mapped status in the OpenAPI document. A host with an endpoint whose
  fault type is not mapped does not start; a mapping that gives a member no error status, or throws
  for one, fails where it is registered. `AddFaultResponses` calls `AddProblemDetails()`, which a
  Native AOT host needs to write a problem.
- **`CodoMetis.TypeKit`**: `Recover` on both `Result` shapes, the error branch's `Bind`: the selector's
  result replaces an error, a success or another error, and a success passes untouched.
  `RecoverAsync` takes an asynchronous selector and continues a pending `Task<Result<…>>`, as the other
  combinators do.
- **`CodoMetis.TypeKit.Serilog`**, a new package: `Destructure.WithTypeKit()` logs every value object as
  what it prints, also where Serilog destructures it (`{@Key}`, or a record holding one). Without it,
  Serilog read the public `Value`, so a value object masked by a hand-written `ToString()` was logged
  unmasked there. Nothing is registered per type; Serilog 4.0.0 or later.
- **`CodoMetis.TypeKit.Generators`** README: "A value that must not be printed", the `ToString()` seam
  as the way to mask a value, what still carries it, and why a compliance classification belongs on
  the logging method's parameter, not on the type.
- **`CodoMetis.TypeKit.Testing`**, a new package for test projects: `ShouldBeSome()`, `ShouldBeNone()`,
  `ShouldBeSuccess()` and `ShouldBeError()` (with or without the expected error) on `Option`, both
  `Result` shapes. They hand back the value or the error for the test's own assertions, and otherwise
  throw a `TypeKitAssertionException` that names the error found and never prints a value. An
  uninitialized result fails every assertion as such. No test framework dependency.

### Changed

- **`CodoMetis.TypeKit.Generators`** depends on `Metalama.Framework` 2026.1.29 or later (was 2026.1.28),
  the latest of the 2026.1 line that MIT maintenance covers.

### Fixed

- **`CodoMetis.TypeKit.AspNetCore`** README: a minimal API answers a body a value object refuses with
  an empty `400`, with `AddProblemDetails()` too; it said that call gives the response a body, which
  takes `UseStatusCodePages()` as well.

## 1.0.0 — 2026-09-28

The first release.

### Added

- **`CodoMetis.TypeKit`**: `Option<T>`, `Result<T, TError>` and `Result<TError>`, with no public
  `.Value` or `.Error`, and the `Option.None()`, `Result.Success(...)` and `Result.Error(...)`
  markers that convert to whichever one a method returns. A `default` `Option` is `None`; a
  `default` `Result` is uninitialized, and every member that would pick a branch throws on it.
  `Result<TError>` converts to `bool` for a success; `Result<T, TError>` does not, since its value
  could itself be a `bool`.
  `ToString()` never prints the content, and none of them serializes: System.Text.Json refuses them
  with `NotSupportedException` in both directions instead of writing `{}`, a nullable one too, and a
  converter registered on the options takes precedence. `OrNull()` converts an `Option` of a value
  type or of a reference type to a nullable at the boundary.
  - Every deliberate refusal, of the base package and of generated code, says what to do instead and
    ends with a link to its explanation under "Why does this throw?" in the package README; the
    generators' build errors link to the README's Build errors table.
  - Combinators: `Map`, `Bind`, `MapError`, `Tap`, `TapError`, `Ensure` (a rule checked inside a
    pipeline), `Match`, `TryGetValue`, and query syntax with any number of `from` clauses, for
    `Option` and `Result` alike.
  - Pipelines: `MapAsync`/`BindAsync`, and an `…Async` continuation of `Map`, `Bind`, `MapError`,
    `Tap`, `TapError` and `Ensure` on a `Task<Result<…>>`, so a chain is awaited once; `Zip` for two
    to six results; `Sequence` and `Traverse` over a sequence. All stop at the first error. A
    callback that returns a `Task` is awaited, in `TapAsync` and `TapErrorAsync` alike.
  - Lookups that return an `Option`: `GetValueOrNone(key)` on a dictionary, and `FirstOrNone()` and
    `LastOrNone()` with or without a predicate.
  - The value-object contracts (`IValue<T>`, `IValidatedValue<TSelf, T, TFault>`,
    `IValueObject<TSelf, T>`), `OrderId.New()` for version 7 Guid identifiers, and
    `StoredJsonConverterFactory` for JSON the application stored itself.
- **`CodoMetis.TypeKit.Analyzers`**, arriving with the base package, in C# files and Razor
  components alike; where Metalama compiles a project, on the code it transformed. Each rule links to
  its section of the analyzer README:
  - Errors: CMTK0001 (no `default` of a value object, an `Option`, a `Result` or a
    `[RequireCustomInitialization]` struct; a `default` only compared (`==`, `Equals`, `ThrowIfEqual`,
    an assertion such as `Assert.NotEqual` or `ShouldNotBe`) or assigned to the `out` parameter of a
    `bool` Try method is allowed), CMTK0002 (a value object in a project that does not reference the
    generators), CMTK0004 (`Materialize`, which skips validation, called outside the EF Core
    satellite).
  - Warnings: CMTK0003 (an ignored `Result` or `Option`, or a collection of them the statement made,
    such as `await Task.WhenAll(ids.Select(orders.CancelAsync))`; a `Task` of one converted to a plain
    `Task`, a method group's included), CMTK0005 (an array or span of such a struct created with a
    length), CMTK0006 (a member of such a type that nothing assigns), CMTK0008 (the values of two
    different value objects compared, through `==`, `Equals`, `string.Equals`, a comparer or a LINQ
    join, `join … on a.Value equals b.Value` and `Join`/`GroupJoin`/`LeftJoin`/`RightJoin`, or two
    value objects of different types compared through `Equals`), CMTK0009 (a call that hands out a
    `default` instance when it finds nothing: `FirstOrDefault`, `Find`, `GetValueOrDefault`,
    `Option.OrDefault()` and their kind, on immutable collections too, and `FirstOrDefaultAsync` and
    its kind on `IAsyncEnumerable` and in EF Core).
  - Info: CMTK0007 (`FromKnownGood` given a parameter).
  - The analyzer loads in every .NET 10 SDK: it compiles against Roslyn 5.0.0, the compiler of the
    10.0.1xx band.
- **`CodoMetis.TypeKit.Generators`**: a one-line value-object declaration gets its constructor,
  `Value`, `From`, `TryFrom` and `FromKnownGood` (both derived from the hand-written `Create`),
  `Revalidate()` for values read back without validation, a JSON converter,
  `IParsable`/`ISpanParsable`/`IUtf8SpanParsable`, formatting in the invariant culture, comparison,
  `IConvertible`, a `TypeConverter` and `GetValue()`/`ValueOrNull()` extensions.
  - Every generated way into a validated value object applies `Create`.
  - The JSON is the wrapped type's, byte for byte, under the application's options, as a value and as
    a dictionary key; formatting, comparison and JSON cost about what the wrapped type's own do.
  - A refusal names the value object and the fault, or the wrapped type it could not read, and never
    quotes the input.
  - Seams: a hand-written `TryFrom`, `FromKnownGood`, `Revalidate`, `CompareTo(TSelf)` or `ToString()`
    is kept, and what depends on it derived from it; a base record's `sealed` `ToString()` counts.
  - A value object holds its wrapped value alone, and its equality is that value's. A declaration
    that cannot be generated, or that would be generated wrongly (state beside the wrapped value, a
    hand-written equality, an explicit implementation of an interface the generators implement), is a
    build error naming it (CMTK1000–CMTK1012).
  - Metalama 2026.1, and no Metalama license is needed to build.
- **`CodoMetis.TypeKit.EntityFrameworkCore`**: `UseTypeKit()` maps every value object to a column
  of the type it wraps, with nothing registered per type, including keys, foreign keys, nullable
  properties and primitive collections, and translates `.Value`, `GetValue()` and `ValueOrNull()`
  in queries to the bare column, collection elements included. A key over an integer is generated by
  the database, as a key of that integer type is; on SQLite, with `UseAutoincrement()` (see the
  README). EF Core 10.0.12 or later, with a relational provider.
- **`CodoMetis.TypeKit.AspNetCore`**: `AddTypeKit()` on `AddOpenApi` gives every value object the
  schema ASP.NET publishes for the type it wraps, wherever it appears: properties, bodies,
  containers, and route, query and header parameters, a nullable one admitting null there as the
  wrapped type does, whether it is a component or inlined. A nested value object's component is named
  after its nesting chain. Microsoft.AspNetCore.OpenApi 10.0.12 or later.
- `UseTypeKit()`, `AddEntityFrameworkTypeKit()` and `AddTypeKit()` live in EF Core's and
  dependency injection's namespaces, so a host adds them without a `using`.
- **Native AOT**, for every package that runs in an application. The run-time packages are built with
  the trim and AOT analyzers on, and the generated code is published with Native AOT and run in the
  consumer smoke test. With source-generated JSON a context lists the value objects, not what they
  wrap. The EF Core satellite works with a compiled model and precompiled queries, which is how EF
  Core runs under Native AOT. The OpenAPI satellite needs the wrapped types in the host's
  `JsonSerializerContext`, and says which one is missing.
