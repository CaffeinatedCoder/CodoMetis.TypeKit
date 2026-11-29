using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using CodoMetis.TypeKit.Generators.Probes;

namespace CodoMetis.TypeKit.Unions.Tests;

/// <summary>A value object beside a string: a JSON string is both cases', so the serializer asks neither.</summary>
public union CountOrText(ProbeCount, string);

[JsonSerializable(typeof(Beside<ProbeCount>))]
[JsonSerializable(typeof(Beside<ProbePercentage>))]
[JsonSerializable(typeof(Beside<ProbeTimestamp>))]
[JsonSerializable(typeof(Beside<ProbeId>))]
[JsonSerializable(typeof(Beside<ProbeWeekday>))]
[JsonSerializable(typeof(Beside<ProbeUri>))]
[JsonSerializable(typeof(Beside<ProbeInstant>))]
[JsonSerializable(typeof(Beside<ProbeLocalDate>))]
[JsonSerializable(typeof(Beside<ProbeCode>))]
[JsonSerializable(typeof(CountOrText))]
public sealed partial class UnreadableCaseContext : JsonSerializerContext;

/// <summary>
/// A union whose case is a value object refuses input the value object cannot read as the value object does on its
/// own: the same exception, message for message, with no inner exception and never the input
/// (<c>UnreadableInputTests</c> in the generators' tests holds the value object alone).
/// </summary>
/// <remarks>
/// The union is declared here, in an assembly without the Generators package, over value objects woven elsewhere
/// (issue 213). The serializer hands the token to the case's converter and lets its <see cref="JsonException"/>
/// through unchanged, under reflection and under a source-generated context. Where the serializer answers before
/// any case is asked, for a token two cases take, its message names the token's kind and the union, and no input.
/// </remarks>
public sealed class UnionUnreadableInputTests
{
    private const string Secret = "http://[SECRET-7f3a";

    /// <summary>The end of every such message: the link to the README's explanation of the refusal.</summary>
    private const string Why = " See https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/main/src/CodoMetis.TypeKit/README.md#a-value-object-could-not-read-the-input";

    private static readonly string SecretJson = JsonSerializer.Serialize(Secret);

    private static readonly Dictionary<string, Func<JsonSerializerOptions>> Resolvers = new()
    {
        ["reflection"] = () => new JsonSerializerOptions { TypeInfoResolver = new DefaultJsonTypeInfoResolver() },
        ["a source-generated context"] = () => new JsonSerializerOptions { TypeInfoResolver = UnreadableCaseContext.Default },
    };

    private abstract record Row(string? Message)
    {
        public abstract JsonException InUnion(JsonSerializerOptions options);
        public abstract JsonException Alone();
    }

    private sealed record Row<T>(string? Message) : Row(Message) where T : notnull
    {
        public override JsonException InUnion(JsonSerializerOptions options) => Should.Throw<JsonException>(() => JsonSerializer.Deserialize<Beside<T>>(SecretJson, options));
        public override JsonException Alone() => Should.Throw<JsonException>(() => JsonSerializer.Deserialize<T>(SecretJson));
    }

    private static Row Unreadable<T>(string valueObject, string wrapped) where T : notnull => new Row<T>($"{valueObject} could not read the JSON value as {wrapped}.{Why}");

    /// <summary>One value object per way the generated converter reads, as <c>UnreadableInputTests</c> has them, and a validated one whose rule refuses the text.</summary>
    private static readonly Dictionary<string, Row> Rows = new()
    {
        ["int"] = Unreadable<ProbeCount>("ProbeCount", "Int32"),
        ["validated int"] = Unreadable<ProbePercentage>("ProbePercentage", "Int32"),
        ["DateTime"] = Unreadable<ProbeTimestamp>("ProbeTimestamp", "DateTime"),
        ["Guid"] = Unreadable<ProbeId>("ProbeId", "Guid"),
        ["enum"] = Unreadable<ProbeWeekday>("ProbeWeekday", "DayOfWeek"),
        ["Uri"] = Unreadable<ProbeUri>("ProbeUri", "Uri"),
        ["NodaTime Instant"] = Unreadable<ProbeInstant>("ProbeInstant", "Instant"),
        ["NodaTime LocalDate"] = Unreadable<ProbeLocalDate>("ProbeLocalDate", "LocalDate"),
        ["a validated string its rule refuses"] = new Row<ProbeCode>(null),
    };

    public static TheoryData<string, string> Cells =>
    [
        .. from row in Rows.Keys
           from resolver in Resolvers.Keys
           select (row, resolver)
    ];

    [Theory]
    [MemberData(nameof(Cells))]
    public void A_value_object_case_refuses_unreadable_input_as_the_value_object_does_and_never_quotes_it(string row, string resolver)
    {
        var inUnion = Rows[row].InUnion(Resolvers[resolver]());
        var alone = Rows[row].Alone();

        inUnion.Message.ShouldBe(alone.Message, $"{row} under {resolver}");
        if (Rows[row].Message is { } message) inUnion.Message.ShouldBe(message, $"{row} under {resolver}");
        inUnion.InnerException.ShouldBeNull($"{row} under {resolver}");
        inUnion.Message.ShouldNotContain("SECRET", Case.Insensitive, $"{row} under {resolver}");
        inUnion.Path.ShouldBe(alone.Path, $"{row} under {resolver}");
    }

    public static TheoryData<string> ResolverNames => [.. Resolvers.Keys];

    /// <summary>The serializer's own refusal, before any converter: it names the token's kind and the union.</summary>
    [Theory]
    [MemberData(nameof(ResolverNames))]
    public void A_token_two_cases_take_is_refused_by_the_serializer_without_the_input(string resolver)
    {
        var exception = Should.Throw<JsonException>(() => JsonSerializer.Deserialize<CountOrText>(SecretJson, Resolvers[resolver]()));

        exception.Message.ShouldContain($"is ambiguous for union type '{typeof(CountOrText)}'");
        for (Exception? current = exception; current is not null; current = current.InnerException)
            current.Message.ShouldNotContain("SECRET", Case.Insensitive);
    }
}
