// C# 15 unions and System.Text.Json's support for them are .NET 11's: the net10.0 run has nothing to observe.
#if NET11_0_OR_GREATER
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace CodoMetis.TypeKit.Facts;

/// <summary>
/// design/knowledge/KB-079: a classifier named by <see cref="JsonUnionAttribute.TypeClassifier"/> picks a union's case by
/// the token, so a case with a converter of its own and another case are each read, under reflection and under a
/// source-generated context, where without one the other case's token is ambiguous (KB-075).
/// </summary>
public sealed partial class KB079
{
    [JsonConverter(typeof(TextConverter))]
    public readonly record struct Text(string Value);

    public sealed class TextConverter : JsonConverter<Text>
    {
        public override Text Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => new(reader.GetString()!);

        public override void Write(Utf8JsonWriter writer, Text value, JsonSerializerOptions options) => writer.WriteStringValue(value.Value);
    }

    /// <summary>A string is the text and a number the number; any other token is no case, and the serializer says so.</summary>
    public sealed class TextOrNumberClassifier : JsonTypeClassifierFactory
    {
        public override bool CanClassify(JsonTypeClassifierContext context) => context.DeclaringType == typeof(ClassifiedTextOrNumber);

        public override JsonTypeClassifier CreateJsonClassifier(JsonTypeClassifierContext context, JsonSerializerOptions options) =>
            static (ref reader) => reader.TokenType switch
            {
                JsonTokenType.String => typeof(Text),
                JsonTokenType.Number => typeof(int),
                _ => null,
            };
    }

    [JsonUnion(TypeClassifier = typeof(TextOrNumberClassifier))]
    public union ClassifiedTextOrNumber(Text, int);

    [JsonSerializable(typeof(ClassifiedTextOrNumber))]
    public sealed partial class ClassifiedContext : JsonSerializerContext;

    public static TheoryData<string> Resolvers => ["reflection", "a source-generated context"];

    private static JsonSerializerOptions Options(string resolver) => new()
    {
        TypeInfoResolver = resolver == "reflection" ? new DefaultJsonTypeInfoResolver() : ClassifiedContext.Default,
    };

    [Theory]
    [MemberData(nameof(Resolvers))]
    public void The_classifier_reads_each_case_by_its_token(string resolver)
    {
        var options = Options(resolver);

        JsonSerializer.Deserialize<ClassifiedTextOrNumber>("\"a\"", options).Value.ShouldBe(new Text("a"));
        JsonSerializer.Deserialize<ClassifiedTextOrNumber>("5", options).Value.ShouldBe(5);
        JsonSerializer.Serialize<ClassifiedTextOrNumber>(new Text("a"), options).ShouldBe("\"a\"");
    }

    /// <summary>A token the classifier gives no case is the serializer's refusal, naming the token's kind and not the text.</summary>
    [Theory]
    [MemberData(nameof(Resolvers))]
    public void A_token_the_classifier_gives_no_case_is_refused(string resolver) =>
        Should.Throw<JsonException>(() => JsonSerializer.Deserialize<ClassifiedTextOrNumber>("""{"s3cr3t":1}""", Options(resolver)))
              .Message.ShouldSatisfyAllConditions(
                  message => message.ShouldStartWith($"The custom type classifier for union type '{typeof(ClassifiedTextOrNumber)}' ret"),
                  message => message.ShouldNotContain("s3cr3t"));
}
#endif
