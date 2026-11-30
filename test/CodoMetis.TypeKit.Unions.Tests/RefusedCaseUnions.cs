using System.Text.Json.Serialization;

namespace CodoMetis.TypeKit.Unions.Tests;

/// <summary>
/// A union of <typeparamref name="T"/> and a <see cref="bool"/>, declared once and closed over whatever a test puts
/// beside the flag: every struct the base package exports by reflection, and each value object by name.
/// </summary>
public union Beside<T>(T, bool) where T : notnull;

// The refused types as a consumer would name them in a union of their own.

public union OptionOrText(Option<int>, string);

public union OutcomeOrNumber(Result<string, string>, int);

public union ErrorOnlyOrFlag(Result<string>, bool);

/// <summary>A union with one case: nothing else can take a token it refuses.</summary>
public union OnlyOption(Option<string>);

/// <summary>Both cases refuse.</summary>
public union OptionOrOutcome(Option<string>, Result<int, string>);

/// <summary>A property of a union type, in a shape of its own.</summary>
public sealed record Holder(OptionOrText Value);

// A closed hierarchy whose discriminator System.Text.Json infers, with an option on one of its types.

[JsonPolymorphic(InferClosedTypePolymorphism = true)]
public closed record Event;

public sealed record Created(int Id, Option<string> Note) : Event;

public sealed record Deleted(int Id) : Event;

[JsonSerializable(typeof(OptionOrText))]
[JsonSerializable(typeof(OutcomeOrNumber))]
[JsonSerializable(typeof(ErrorOnlyOrFlag))]
[JsonSerializable(typeof(OnlyOption))]
[JsonSerializable(typeof(OptionOrOutcome))]
[JsonSerializable(typeof(Holder))]
[JsonSerializable(typeof(Event))]
public sealed partial class RefusedCaseContext : JsonSerializerContext;
