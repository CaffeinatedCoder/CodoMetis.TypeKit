#if NET11_0_OR_GREATER
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using CodoMetis.TypeKit.ClosedSets;
using CodoMetis.TypeKit.ValueObjects;

namespace CodoMetis.TypeKit.Generators.Tests.Net11;

// The catalogue ValueObjectUnionClassifier is held over (issue 322): a union with a value object or a closed set
// among its cases, and beside each the same union over what the cases wrap, which the serializer reads on its own.

public readonly partial record struct CaseId : IValue<Guid>;

public readonly partial record struct CaseSku : IValue<string>;

public readonly partial record struct CaseCount : IValue<int>;

public readonly partial record struct CaseAmount : IValue<decimal>;

public readonly partial record struct CaseRatio : IValue<double>;

public readonly partial record struct CaseFlag : IValue<bool>;

public readonly partial record struct CaseMoment : IValue<DateTime>;

/// <summary>A value object that is a class.</summary>
public sealed partial record CaseLabel : IValue<string>;

public sealed partial class CaseStatus : IClosedSet<CaseStatus>
{
    public static readonly CaseStatus Open = new();
    public static readonly CaseStatus Closed = new();
}

public sealed class CasePoint
{
    public int X { get; set; }
}

#pragma warning disable SYSLIB1227 // The source generator's word for what the classifier settles (KB-075).
public union IdOrNumber(CaseId, int);
public union GuidOrNumberControl(Guid, int);

public union SkuOrCount(CaseSku, CaseCount);
public union TextOrNumberControl(string, int);

public union CountOrFlag(CaseCount, bool);
public union NumberOrFlagControl(int, bool);

public union AmountOrText(CaseAmount, string);
public union DecimalOrTextControl(decimal, string);

public union RatioOrText(CaseRatio, string);
public union DoubleOrTextControl(double, string);

public union FlagOrNumber(CaseFlag, int);
public union FlagOrNumberControl(bool, int);

public union MomentOrNumber(CaseMoment, int);
public union DateTimeOrNumberControl(DateTime, int);

public union IdOrPoint(CaseId, CasePoint);
public union GuidOrPointControl(Guid, CasePoint);

public union IdOrNumbers(CaseId, int[]);
public union GuidOrNumbersControl(Guid, int[]);

public union NullableCountOrText(CaseCount?, string);
public union NullableNumberOrTextControl(int?, string);

public union LabelOrNumber(CaseLabel, int);

public union StatusOrNumber(CaseStatus, int);

public union IdOrCountOrFlag(CaseId, CaseCount, bool);
public union GuidOrNumberOrFlagControl(Guid, int, bool);

/// <summary>Two cases that both write a string: no classifier can tell them apart by the token.</summary>
public union SkuOrId(CaseSku, CaseId);
public union TextOrGuidControl(string, Guid);

/// <summary>A union that names the classifier itself.</summary>
[JsonUnion(TypeClassifier = typeof(ValueObjectUnionClassifier))]
public union NamedIdOrNumber(CaseId, int);
#pragma warning restore SYSLIB1227

public sealed record CaseHolder(IdOrNumber Id, IdOrNumber[] Ids);

[JsonSerializable(typeof(IdOrNumber))]
[JsonSerializable(typeof(GuidOrNumberControl))]
[JsonSerializable(typeof(SkuOrCount))]
[JsonSerializable(typeof(TextOrNumberControl))]
[JsonSerializable(typeof(CountOrFlag))]
[JsonSerializable(typeof(NumberOrFlagControl))]
[JsonSerializable(typeof(AmountOrText))]
[JsonSerializable(typeof(DecimalOrTextControl))]
[JsonSerializable(typeof(RatioOrText))]
[JsonSerializable(typeof(DoubleOrTextControl))]
[JsonSerializable(typeof(FlagOrNumber))]
[JsonSerializable(typeof(FlagOrNumberControl))]
[JsonSerializable(typeof(MomentOrNumber))]
[JsonSerializable(typeof(DateTimeOrNumberControl))]
[JsonSerializable(typeof(IdOrPoint))]
[JsonSerializable(typeof(GuidOrPointControl))]
[JsonSerializable(typeof(IdOrNumbers))]
[JsonSerializable(typeof(GuidOrNumbersControl))]
[JsonSerializable(typeof(NullableCountOrText))]
[JsonSerializable(typeof(NullableNumberOrTextControl))]
[JsonSerializable(typeof(LabelOrNumber))]
[JsonSerializable(typeof(StatusOrNumber))]
[JsonSerializable(typeof(IdOrCountOrFlag))]
[JsonSerializable(typeof(GuidOrNumberOrFlagControl))]
[JsonSerializable(typeof(SkuOrId))]
[JsonSerializable(typeof(TextOrGuidControl))]
[JsonSerializable(typeof(NamedIdOrNumber))]
[JsonSerializable(typeof(CaseHolder))]
[JsonSerializable(typeof(AmountOrNumber))]
internal sealed partial class UnionClassifierContext : JsonSerializerContext;

/// <summary>
/// With <see cref="ValueObjectUnionClassifier"/> in the options, a union over value objects reads every document
/// as the same union over the wrapped types reads it, and refuses what that one refuses (issue 322, decision 151):
/// under reflection and under a source-generated context that lists no wrapped type, and under each number handling.
/// </summary>
public sealed class UnionClassifierTests
{
    private const string Id = "0199a3f4-1c00-7000-8000-000000000001";

    private static readonly Dictionary<string, Func<JsonSerializerOptions>> Resolvers = new()
    {
        ["reflection"] = () => new JsonSerializerOptions { TypeInfoResolver = new DefaultJsonTypeInfoResolver() },
        ["a source-generated context"] = () => new JsonSerializerOptions { TypeInfoResolver = UnionClassifierContext.Default },
    };

    private static readonly Dictionary<string, Action<JsonSerializerOptions>> Settings = new()
    {
        ["the defaults"] = _ => { },
        ["numbers read from strings"] = options => options.NumberHandling = JsonNumberHandling.AllowReadingFromString,
        ["numbers written as strings"] = options => options.NumberHandling = JsonNumberHandling.WriteAsString | JsonNumberHandling.AllowReadingFromString,
        ["named floating-point literals"] = options => options.NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals,
        ["case-insensitive names"] = options => options.PropertyNameCaseInsensitive = true,
    };

    /// <summary>A union over generated types and the same union over what they wrap.</summary>
    private static readonly (Type Union, Type Control)[] Pairs =
    [
        (typeof(IdOrNumber), typeof(GuidOrNumberControl)),
        (typeof(SkuOrCount), typeof(TextOrNumberControl)),
        (typeof(CountOrFlag), typeof(NumberOrFlagControl)),
        (typeof(AmountOrText), typeof(DecimalOrTextControl)),
        (typeof(RatioOrText), typeof(DoubleOrTextControl)),
        (typeof(FlagOrNumber), typeof(FlagOrNumberControl)),
        (typeof(MomentOrNumber), typeof(DateTimeOrNumberControl)),
        (typeof(IdOrPoint), typeof(GuidOrPointControl)),
        (typeof(IdOrNumbers), typeof(GuidOrNumbersControl)),
        (typeof(NullableCountOrText), typeof(NullableNumberOrTextControl)),
        (typeof(LabelOrNumber), typeof(TextOrNumberControl)),
        (typeof(IdOrCountOrFlag), typeof(GuidOrNumberOrFlagControl)),
        (typeof(SkuOrId), typeof(TextOrGuidControl)),
    ];

    /// <summary>One document per token kind, and the texts a number handling or a wrapped type reads.</summary>
    private static readonly string[] Documents =
    [
        $"\"{Id}\"", "\"A-1\"", "\"5\"", "\"NaN\"", "\"2026-12-03T10:00:00Z\"", "5", "1.5", "true", "false", "null", """{"X":1}""", """{"x":1}""", "[1,2]", "[]",
    ];

    public static TheoryData<string, string, string, string> Rows
    {
        get
        {
            var rows = new TheoryData<string, string, string, string>();
            foreach (var (union, _) in Pairs)
            foreach (var resolver in Resolvers.Keys)
            foreach (var setting in Settings.Keys)
            foreach (var document in Documents)
                rows.Add(union.Name, resolver, setting, document);

            return rows;
        }
    }

    private static JsonSerializerOptions Options(string resolver, string setting, bool classifier = true)
    {
        var options = Resolvers[resolver]();
        Settings[setting](options);
        if (classifier) options.TypeClassifiers.Add(new ValueObjectUnionClassifier());
        return options;
    }

    /// <summary>What a read answers: the value written again, which is the wrapped types' JSON byte for byte, or that it was refused.</summary>
    private static string Read(Type union, string document, JsonSerializerOptions options)
    {
        try
        {
            return JsonSerializer.Serialize(JsonSerializer.Deserialize(document, union, options), union, options);
        }
        catch (JsonException)
        {
            return "refused";
        }
    }

    [Theory]
    [MemberData(nameof(Rows))]
    public void A_union_over_value_objects_reads_as_the_same_union_over_the_wrapped_types(string union, string resolver, string setting, string document)
    {
        var (type, control) = Pairs.Single(pair => pair.Union.Name == union);
        var options = Options(resolver, setting);

        Read(type, document, options).ShouldBe(Read(control, document, options));
    }

    /// <summary>The catalogue is worth its rows: over it the control reads documents, and without the classifier the union reads fewer.</summary>
    [Fact]
    public void Without_the_classifier_the_catalogue_s_unions_read_less_than_their_controls()
    {
        var options = Options("reflection", "the defaults", classifier: false);
        var read = 0;
        var lost = 0;

        foreach (var (union, control) in Pairs)
        foreach (var document in Documents)
        {
            if (Read(control, document, options) is "refused" or "null") continue;

            read++;
            if (Read(union, document, options) == "refused") lost++;
        }

        read.ShouldBeGreaterThan(40);
        lost.ShouldBeGreaterThan(15);
    }

    public static TheoryData<string> ResolverNames => [.. Resolvers.Keys];

    [Theory]
    [MemberData(nameof(ResolverNames))]
    public void Each_case_is_read_by_its_token(string resolver)
    {
        var options = Options(resolver, "the defaults");

        JsonSerializer.Deserialize<IdOrNumber>("5", options).Value.ShouldBe(5);
        JsonSerializer.Deserialize<IdOrNumber>($"\"{Id}\"", options).Value.ShouldBe(CaseId.From(Guid.Parse(Id)));
        JsonSerializer.Deserialize<SkuOrCount>("\"A-1\"", options).Value.ShouldBe(CaseSku.From("A-1"));
        JsonSerializer.Deserialize<SkuOrCount>("5", options).Value.ShouldBe(CaseCount.From(5));
        JsonSerializer.Deserialize<NullableCountOrText>("5", options).Value.ShouldBe(CaseCount.From(5));
        JsonSerializer.Deserialize<LabelOrNumber>("\"A-1\"", options).Value.ShouldBe(CaseLabel.From("A-1"));
    }

    [Theory]
    [MemberData(nameof(ResolverNames))]
    public void A_closed_set_takes_a_string(string resolver)
    {
        var options = Options(resolver, "the defaults");

        JsonSerializer.Deserialize<StatusOrNumber>("\"Open\"", options).Value.ShouldBe(CaseStatus.Open);
        JsonSerializer.Deserialize<StatusOrNumber>("5", options).Value.ShouldBe(5);
    }

    [Theory]
    [MemberData(nameof(ResolverNames))]
    public void A_union_inside_a_record_and_an_array_is_read_too(string resolver)
    {
        var holder = JsonSerializer.Deserialize<CaseHolder>($$"""{"Id":5,"Ids":["{{Id}}",6]}""", Options(resolver, "the defaults"))!;

        holder.Id.Value.ShouldBe(5);
        holder.Ids.Select(id => id.Value).ShouldBe([CaseId.From(Guid.Parse(Id)), 6]);
    }

    /// <summary>A union that names the classifier needs nothing in the options.</summary>
    [Theory]
    [MemberData(nameof(ResolverNames))]
    public void A_union_can_name_the_classifier(string resolver)
    {
        var options = Options(resolver, "the defaults", classifier: false);

        JsonSerializer.Deserialize<NamedIdOrNumber>("5", options).Value.ShouldBe(5);
        JsonSerializer.Deserialize<NamedIdOrNumber>($"\"{Id}\"", options).Value.ShouldBe(CaseId.From(Guid.Parse(Id)));
    }

    /// <summary>A token two cases take, or none, is the serializer's refusal, naming the union and the token's kind and never the document.</summary>
    [Theory]
    [MemberData(nameof(ResolverNames))]
    public void A_token_no_single_case_takes_is_refused_and_never_guessed(string resolver)
    {
        var options = Options(resolver, "the defaults");

        Should.Throw<JsonException>(() => JsonSerializer.Deserialize<SkuOrId>("\"s3cr3t\"", options)).Message.ShouldSatisfyAllConditions(
            message => message.ShouldStartWith($"The custom type classifier for union type '{typeof(SkuOrId)}' returned null for JSON token type 'String'"),
            message => message.ShouldNotContain("s3cr3t"));
        Should.Throw<JsonException>(() => JsonSerializer.Deserialize<IdOrNumber>("true", options))
              .Message.ShouldStartWith($"The custom type classifier for union type '{typeof(IdOrNumber)}' returned null for JSON token type 'True'");
    }

    /// <summary>
    /// A converter the options hold for the wrapped type decides the token, as it decides the JSON: a decimal written
    /// as a string is read from a string, where the serializer, seeing a converter of the application's, reads nothing.
    /// </summary>
    [Theory]
    [MemberData(nameof(ResolverNames))]
    public void A_described_converter_for_the_wrapped_type_decides_the_token(string resolver)
    {
        var options = Options(resolver, "the defaults");
        options.Converters.Add(new DecimalStringJsonConverter());

        JsonSerializer.Serialize<AmountOrNumber>(CaseAmount.From(1.5m), options).ShouldBe("\"1.5\"");
        JsonSerializer.Deserialize<AmountOrNumber>("\"1.5\"", options).Value.ShouldBe(CaseAmount.From(1.5m));
        JsonSerializer.Deserialize<AmountOrNumber>("5", options).Value.ShouldBe(5);
    }

    /// <summary>A union with no generated case is the serializer's, as if the classifier were not there.</summary>
    [Fact]
    public void A_union_without_a_generated_case_is_left_to_the_serializer()
    {
        var options = Options("reflection", "the defaults");

        options.GetTypeInfo(typeof(GuidOrNumberControl)).TypeClassifier.ShouldBeNull();
        options.GetTypeInfo(typeof(IdOrNumber)).TypeClassifier.ShouldNotBeNull();
    }
}

#pragma warning disable SYSLIB1227
public union AmountOrNumber(CaseAmount, int);
#pragma warning restore SYSLIB1227
#endif
