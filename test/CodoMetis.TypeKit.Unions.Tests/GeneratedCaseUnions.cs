using System.Text.Json.Serialization;
using CodoMetis.TypeKit.Generators.Probes;

namespace CodoMetis.TypeKit.Unions.Tests;

// One union per shape the generators weave, each beside a bool, and the same union over what the shape wraps.
// A case with a converter of its own may write any token, so only its own token is read without a classifier (KB-068).

/// <summary>A plain value object, a struct.</summary>
public union NameOrFlag(ProbeName, bool);

/// <summary>A validated value object, a struct.</summary>
public union CodeOrFlag(ProbeCode, bool);

/// <summary>A plain value object, a record class.</summary>
public union LabelOrFlag(ProbeLabel, bool);

/// <summary>A closed set.</summary>
public union StatusOrFlag(ProbeStatus, bool);

/// <summary>A fault set.</summary>
public union ArticleFaultOrFlag(ProbeArticleFault, bool);

/// <summary>Two generated types and nothing else: with neither a case, the serializer has no union to write.</summary>
public union NameOrStatus(ProbeName, ProbeStatus);

/// <summary>What each of the above is over the wrapped type.</summary>
public union TextOrFlag(string, bool);

[JsonSerializable(typeof(NameOrFlag))]
[JsonSerializable(typeof(CodeOrFlag))]
[JsonSerializable(typeof(LabelOrFlag))]
[JsonSerializable(typeof(StatusOrFlag))]
[JsonSerializable(typeof(ArticleFaultOrFlag))]
[JsonSerializable(typeof(NameOrStatus))]
[JsonSerializable(typeof(TextOrFlag))]
public sealed partial class GeneratedCaseContext : JsonSerializerContext;
