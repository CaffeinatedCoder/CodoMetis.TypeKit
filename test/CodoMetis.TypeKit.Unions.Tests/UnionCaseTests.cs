using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using CodoMetis.TypeKit.Generators.Probes;
using CodoMetis.TypeKit.ValueObjects;

namespace CodoMetis.TypeKit.Unions.Tests;

/// <summary>
/// A value object, a closed set or a fault set is a case of a C# 15 union for System.Text.Json, under reflection as
/// under a source-generated context, and the union writes it as the same union writes what it wraps.
/// </summary>
/// <remarks>
/// <para>
/// The generators marked the type itself <c>[CompilerGenerated]</c>, beside the members they add. System.Text.Json
/// 11's reflection resolver takes a union's cases from its constructors and skips a parameter type with that
/// attribute (KB-071), so the case was no case: writing it threw "The runtime type … is not supported by union
/// type …", reading its token threw "JSON token type 'String' is not supported …", and a union of generated types
/// alone threw "must specify at least one union case" (issue 296). A source-generated context listed the case all
/// along, which is why both are run here.
/// </para>
/// <para>
/// Every shape the generators weave is a row. Only the generated case's own token is read: a case with a converter
/// of its own may write any token, so the serializer calls the other case's token ambiguous, for a value object as
/// for any type with a converter (KB-075).
/// </para>
/// </remarks>
public sealed class UnionCaseTests
{
    private abstract record Shape(string Text)
    {
        public abstract Type Union { get; }
        public abstract Type Case { get; }
        public abstract string Write(JsonSerializerOptions options);
        public abstract object? ReadBack(string json, JsonSerializerOptions options);
        public abstract object Original { get; }
    }

    private sealed record Shape<TUnion, TCase>(TCase Value, Func<TCase, TUnion> ToUnion, string Text) : Shape(Text)
        where TUnion : IUnion
        where TCase : notnull
    {
        public override Type Union => typeof(TUnion);
        public override Type Case => typeof(TCase);
        public override object Original => Value;
        public override string Write(JsonSerializerOptions options) => JsonSerializer.Serialize(ToUnion(Value), options);
        public override object? ReadBack(string json, JsonSerializerOptions options) => JsonSerializer.Deserialize<TUnion>(json, options)!.Value;
    }

    private static readonly Dictionary<string, Shape> Shapes = new()
    {
        ["a plain struct"] = new Shape<NameOrFlag, ProbeName>(ProbeName.From("Ab c"), name => name, "Ab c"),
        ["a validated struct"] = new Shape<CodeOrFlag, ProbeCode>(ProbeCode.FromKnownGood("ABC"), code => code, "ABC"),
        ["a record class"] = new Shape<LabelOrFlag, ProbeLabel>(ProbeLabel.From("Ab c"), label => label, "Ab c"),
        ["a closed set"] = new Shape<StatusOrFlag, ProbeStatus>(ProbeStatus.Shipped, status => status, ProbeStatus.Shipped.Name),
        ["a fault set"] = new Shape<ArticleFaultOrFlag, ProbeArticleFault>(ProbeArticleFault.Blank, fault => fault, ProbeArticleFault.Blank.Name),
    };

    private static readonly Dictionary<string, Func<JsonSerializerOptions>> Resolvers = new()
    {
        ["reflection"] = () => new JsonSerializerOptions { TypeInfoResolver = new DefaultJsonTypeInfoResolver() },
        ["a source-generated context"] = () => new JsonSerializerOptions { TypeInfoResolver = GeneratedCaseContext.Default },
    };

    public static TheoryData<string, string> Cells =>
    [
        .. from shape in Shapes.Keys
           from resolver in Resolvers.Keys
           select (shape, resolver)
    ];

    [Theory]
    [MemberData(nameof(Cells))]
    public void A_generated_type_is_a_case_of_the_union(string shape, string resolver)
    {
        var row = Shapes[shape];

        Resolvers[resolver]().GetTypeInfo(row.Union).UnionCases.Select(@case => @case.CaseType)
                             .ShouldBe([row.Case, typeof(bool)], $"{shape} under {resolver}");
    }

    [Theory]
    [MemberData(nameof(Cells))]
    public void The_union_writes_the_case_as_the_same_union_writes_what_it_wraps_and_reads_it_back(string shape, string resolver)
    {
        var row = Shapes[shape];
        var options = Resolvers[resolver]();

        var json = row.Write(options);

        json.ShouldBe(JsonSerializer.Serialize<TextOrFlag>(row.Text, options), $"{shape} under {resolver}");
        row.ReadBack(json, options).ShouldBe(row.Original, $"{shape} under {resolver}");
    }

    /// <summary>
    /// With <see cref="ValueObjectUnionClassifier"/> in the options every shape reads the other case's token too, as the
    /// union over the wrapped type does, in a project that has no generators (issue 322). Without it that token is
    /// ambiguous (KB-075), which the first lines hold as the control.
    /// </summary>
    [Theory]
    [MemberData(nameof(Cells))]
    public void With_the_classifier_the_other_case_s_token_is_read_too(string shape, string resolver)
    {
        var row = Shapes[shape];
        var plain = Resolvers[resolver]();
        var options = Resolvers[resolver]();
        options.TypeClassifiers.Add(new ValueObjectUnionClassifier());

        JsonSerializer.Deserialize<TextOrFlag>("true", plain).Value.ShouldBe(true, "the control");
        Should.Throw<JsonException>(() => row.ReadBack("true", plain)).Message.ShouldContain("is ambiguous for union type");

        row.ReadBack("true", options).ShouldBe(true, $"{shape} under {resolver}");
        row.ReadBack(row.Write(options), options).ShouldBe(row.Original, $"{shape} under {resolver}");
    }

    public static TheoryData<string> ResolverNames => [.. Resolvers.Keys];

    /// <summary>
    /// The classifier picks the case and nothing more: a validated value object is still read by its own converter,
    /// so its <c>Create</c> refuses what it refuses anywhere, without the text, and normalises what it accepts.
    /// </summary>
    [Theory]
    [MemberData(nameof(ResolverNames))]
    public void With_the_classifier_a_validated_case_is_still_validated(string resolver)
    {
        var options = Resolvers[resolver]();
        options.TypeClassifiers.Add(new ValueObjectUnionClassifier());

        JsonSerializer.Deserialize<CodeOrFlag>("\" ABC \"", options).Value.ShouldBe(ProbeCode.FromKnownGood("ABC"));

        var refusal = Should.Throw<JsonException>(() => JsonSerializer.Deserialize<CodeOrFlag>("\"s3cr3t\"", options));
        refusal.Message.ShouldContain(nameof(ProbeCode));
        refusal.Message.ShouldNotContain("s3cr3t");
    }

    /// <summary>Two generated cases that both write a string share the token, and no document is given to either by a guess.</summary>
    [Theory]
    [MemberData(nameof(ResolverNames))]
    public void With_the_classifier_two_cases_of_one_token_are_still_refused(string resolver)
    {
        var options = Resolvers[resolver]();
        options.TypeClassifiers.Add(new ValueObjectUnionClassifier());

        Should.Throw<JsonException>(() => JsonSerializer.Deserialize<NameOrStatus>("\"Open\"", options))
              .Message.ShouldStartWith($"The custom type classifier for union type '{typeof(NameOrStatus)}' returned null for JSON token type 'String'");
    }

    /// <summary>With neither case a case, the serializer had no union at all, and said so for every document.</summary>
    [Theory]
    [MemberData(nameof(ResolverNames))]
    public void A_union_of_generated_types_alone_has_its_cases(string resolver)
    {
        var options = Resolvers[resolver]();

        options.GetTypeInfo(typeof(NameOrStatus)).UnionCases.Select(@case => @case.CaseType).ShouldBe([typeof(ProbeName), typeof(ProbeStatus)]);
        JsonSerializer.Serialize<NameOrStatus>(ProbeStatus.Open, options).ShouldBe("\"Open\"");
    }
}
