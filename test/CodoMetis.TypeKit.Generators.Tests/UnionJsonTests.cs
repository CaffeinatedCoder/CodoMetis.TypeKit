#if NET11_0_OR_GREATER
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using CodoMetis.TypeKit.ValueObjects;

namespace CodoMetis.TypeKit.Generators.Tests.Net11;

// Value objects and the unions over them, declared together in this project, which the fabric weaves at C# 15 (issue
// 272). The unions in test/CodoMetis.TypeKit.Unions.Tests are declared in a project without the generators.

public readonly partial record struct KeyOrderId : IValue<Guid>;

public readonly partial record struct KeySku : IValue<string>;

public readonly partial record struct KeyQuantity : IValue<int>;

// SYSLIB1227: the source generator says a case with a converter of its own takes every token (KB-075), what the tests
// below hold.
#pragma warning disable SYSLIB1227
/// <summary>A value object over a <see cref="Guid"/>, written as a string, beside a number.</summary>
public union OrderIdOrNumber(KeyOrderId, int);

/// <summary>A value object over a string beside one over a number.</summary>
public union SkuOrQuantity(KeySku, KeyQuantity);
#pragma warning restore SYSLIB1227

/// <summary>The same union as <see cref="OrderIdOrNumber"/>, with a classifier of the application's own (KB-079).</summary>
[JsonUnion(TypeClassifier = typeof(OrderIdOrNumberClassifier))]
public union ClassifiedOrderIdOrNumber(KeyOrderId, int);

/// <summary>What each union above is over the wrapped types.</summary>
public union GuidOrNumber(Guid, int);

public union TextOrCount(string, int);

/// <summary>A string is the order id and a number the number, written by hand: what <c>ValueObjectUnionClassifier</c> says for every union.</summary>
public sealed class OrderIdOrNumberClassifier : JsonTypeClassifierFactory
{
    public override bool CanClassify(JsonTypeClassifierContext context) => context.DeclaringType == typeof(ClassifiedOrderIdOrNumber);

    public override JsonTypeClassifier CreateJsonClassifier(JsonTypeClassifierContext context, JsonSerializerOptions options) =>
        static (ref reader) => reader.TokenType switch
        {
            JsonTokenType.String => typeof(KeyOrderId),
            JsonTokenType.Number => typeof(int),
            _ => null,
        };
}

[JsonSerializable(typeof(OrderIdOrNumber))]
[JsonSerializable(typeof(SkuOrQuantity))]
[JsonSerializable(typeof(ClassifiedOrderIdOrNumber))]
[JsonSerializable(typeof(GuidOrNumber))]
[JsonSerializable(typeof(TextOrCount))]
internal sealed partial class UnionCaseContext : JsonSerializerContext;

/// <summary>
/// A union whose cases include value objects, declared in a project the generators weave, is written as the same union
/// over the wrapped types writes, byte for byte, under reflection and under a source-generated context (issue 272,
/// check 1). It reads each value object's own token back into that case; a token another case takes too is the
/// serializer's ambiguity without a classifier (decision 140); a classifier of the application's own reads every case, and
/// TypeKit's, <c>ValueObjectUnionClassifier</c>, is held over its own catalogue in <c>UnionClassifierTests</c> (issue 322).
/// </summary>
public sealed class UnionJsonTests
{
    private static readonly Guid Id = Guid.Parse("0199a3f4-1c00-7000-8000-000000000001");

    private const string Secret = "s3cr3t-content";

    private static readonly Dictionary<string, Func<JsonSerializerOptions>> Resolvers = new()
    {
        ["reflection"] = () => new JsonSerializerOptions { TypeInfoResolver = new DefaultJsonTypeInfoResolver() },
        ["a source-generated context"] = () => new JsonSerializerOptions { TypeInfoResolver = UnionCaseContext.Default },
    };

    public static TheoryData<string> ResolverNames => [.. Resolvers.Keys];

    [Theory]
    [MemberData(nameof(ResolverNames))]
    public void A_value_object_declared_beside_the_union_is_its_case(string resolver)
    {
        var options = Resolvers[resolver]();

        options.GetTypeInfo(typeof(OrderIdOrNumber)).UnionCases.Select(@case => @case.CaseType).ShouldBe([typeof(KeyOrderId), typeof(int)]);
        options.GetTypeInfo(typeof(SkuOrQuantity)).UnionCases.Select(@case => @case.CaseType).ShouldBe([typeof(KeySku), typeof(KeyQuantity)]);
    }

    [Theory]
    [MemberData(nameof(ResolverNames))]
    public void Each_case_is_written_as_the_same_union_over_the_wrapped_types_writes_it(string resolver)
    {
        var options = Resolvers[resolver]();

        JsonSerializer.Serialize<OrderIdOrNumber>(KeyOrderId.From(Id), options).ShouldBe(JsonSerializer.Serialize<GuidOrNumber>(Id, options));
        JsonSerializer.Serialize<OrderIdOrNumber>(5, options).ShouldBe(JsonSerializer.Serialize<GuidOrNumber>(5, options));
        JsonSerializer.Serialize<SkuOrQuantity>(KeySku.From("A-1"), options).ShouldBe(JsonSerializer.Serialize<TextOrCount>("A-1", options));
        JsonSerializer.Serialize<SkuOrQuantity>(KeyQuantity.From(5), options).ShouldBe(JsonSerializer.Serialize<TextOrCount>(5, options));
    }

    [Theory]
    [MemberData(nameof(ResolverNames))]
    public void A_value_object_s_own_token_reads_back_into_its_case(string resolver)
    {
        var options = Resolvers[resolver]();
        var json = JsonSerializer.Serialize<OrderIdOrNumber>(KeyOrderId.From(Id), options);

        JsonSerializer.Deserialize<OrderIdOrNumber>(json, options).Value.ShouldBe(KeyOrderId.From(Id));
        JsonSerializer.Deserialize<GuidOrNumber>(json, options).Value.ShouldBe(Id, "the control");
    }

    /// <summary>
    /// A value object has a converter of its own, so it takes every token (KB-075): the number another case takes is
    /// ambiguous, where the same union over the wrapped types reads it, and a union of two value objects reads no token
    /// at all. <c>ValueObjectUnionClassifier</c> in the options reads them (<c>UnionClassifierTests</c>).
    /// </summary>
    [Theory]
    [MemberData(nameof(ResolverNames))]
    public void A_token_another_case_takes_too_is_the_serializer_s_ambiguity(string resolver)
    {
        var options = Resolvers[resolver]();

        JsonSerializer.Deserialize<GuidOrNumber>("5", options).Value.ShouldBe(5, "the control");
        Should.Throw<JsonException>(() => JsonSerializer.Deserialize<OrderIdOrNumber>("5", options))
              .Message.ShouldStartWith($"JSON value type 'Number' is ambiguous for union type '{typeof(OrderIdOrNumber)}'");

        JsonSerializer.Deserialize<TextOrCount>("\"A-1\"", options).Value.ShouldBe("A-1", "the control");
        Should.Throw<JsonException>(() => JsonSerializer.Deserialize<SkuOrQuantity>("\"A-1\"", options))
              .Message.ShouldStartWith($"JSON value type 'String' is ambiguous for union type '{typeof(SkuOrQuantity)}'");
        Should.Throw<JsonException>(() => JsonSerializer.Deserialize<SkuOrQuantity>("5", options))
              .Message.ShouldStartWith($"JSON value type 'Number' is ambiguous for union type '{typeof(SkuOrQuantity)}'");
    }

    /// <summary>A classifier of the application's own picks the case by token, and reads every case the control reads (KB-079).</summary>
    [Theory]
    [MemberData(nameof(ResolverNames))]
    public void A_classifier_of_the_application_s_own_reads_every_case(string resolver)
    {
        var options = Resolvers[resolver]();
        var id = JsonSerializer.Serialize<ClassifiedOrderIdOrNumber>(KeyOrderId.From(Id), options);

        id.ShouldBe(JsonSerializer.Serialize<GuidOrNumber>(Id, options));
        JsonSerializer.Deserialize<ClassifiedOrderIdOrNumber>(id, options).Value.ShouldBe(KeyOrderId.From(Id));
        JsonSerializer.Deserialize<ClassifiedOrderIdOrNumber>("5", options).Value.ShouldBe(5);
    }

    /// <summary>A text that is no <see cref="Guid"/> fails in the value object's own read, which names no input (<c>UnreadableInputTests</c>).</summary>
    [Theory]
    [MemberData(nameof(ResolverNames))]
    public void A_failed_read_of_a_value_object_case_quotes_no_input(string resolver)
    {
        var exception = Should.Throw<JsonException>(() => JsonSerializer.Deserialize<OrderIdOrNumber>($"\"{Secret}\"", Resolvers[resolver]()));

        exception.Message.ShouldContain(nameof(KeyOrderId));
        Messages(exception).ShouldAllBe(message => !message.Contains(Secret));
    }

    private static IEnumerable<string> Messages(Exception? exception)
    {
        for (; exception is not null; exception = exception.InnerException) yield return exception.Message;
    }
}
#endif
