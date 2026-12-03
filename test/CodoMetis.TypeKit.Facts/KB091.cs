// C# 15 unions and System.Text.Json's support for them are .NET 11's: the net10.0 run has nothing to observe.
#if NET11_0_OR_GREATER
using System.Text.Json.Schema;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace CodoMetis.TypeKit.Facts;

/// <summary>
/// design/knowledge/KB-091: a classifier factory in <see cref="JsonSerializerOptions.TypeClassifiers"/> is asked for
/// every union the options read, under reflection and under a source-generated context, after a union's own
/// <see cref="JsonUnionAttribute.TypeClassifier"/>; and the tokens the serializer gives a case are the ones its JSON
/// Schema names, the strings of a named floating-point literal aside.
/// </summary>
public sealed partial class KB091
{
    [JsonConverter(typeof(TextConverter))]
    public readonly record struct Text(string Value);

    public sealed class TextConverter : JsonConverter<Text>
    {
        public override Text Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => new(reader.GetString()!);

        public override void Write(Utf8JsonWriter writer, Text value, JsonSerializerOptions options) => writer.WriteStringValue(value.Value);
    }

    /// <summary>Takes a union with a <see cref="Text"/> case, and records what it was asked.</summary>
    public sealed class TextClassifier : JsonTypeClassifierFactory
    {
        public List<string> Asked { get; } = [];

        public override bool CanClassify(JsonTypeClassifierContext context)
        {
            Asked.Add($"{context.Kind} {context.DeclaringType.Name}({string.Join(", ", context.UnionCases.Select(@case => @case.CaseType.Name + (@case.IsNullable ? "?" : "")))})");
            return context.UnionCases.Any(@case => (Nullable.GetUnderlyingType(@case.CaseType) ?? @case.CaseType) == typeof(Text));
        }

        public override JsonTypeClassifier CreateJsonClassifier(JsonTypeClassifierContext context, JsonSerializerOptions options)
        {
            var text = context.UnionCases.First(@case => (Nullable.GetUnderlyingType(@case.CaseType) ?? @case.CaseType) == typeof(Text)).CaseType;
            return (ref reader) => reader.TokenType switch
            {
                JsonTokenType.String => text,
                JsonTokenType.Number => typeof(int),
                _ => null,
            };
        }
    }

    /// <summary>Answers the number for every token, to show which classifier ran.</summary>
    public sealed class AlwaysNumber : JsonTypeClassifierFactory
    {
        public override bool CanClassify(JsonTypeClassifierContext context) => true;

        public override JsonTypeClassifier CreateJsonClassifier(JsonTypeClassifierContext context, JsonSerializerOptions options) => static (ref _) => typeof(int);
    }

#pragma warning disable SYSLIB1227
    public union TextOrNumber(Text, int);

    public union MaybeTextOrNumber(Text?, int);

    [JsonUnion(TypeClassifier = typeof(AlwaysNumber))]
    public union NamedTextOrNumber(Text, int);
#pragma warning restore SYSLIB1227

    public union StringOrNumber(string, int);

    public union DoubleOrString(double, string);

    public sealed record Holder(TextOrNumber One, TextOrNumber[] Many);

    [JsonSerializable(typeof(TextOrNumber))]
    [JsonSerializable(typeof(MaybeTextOrNumber))]
    [JsonSerializable(typeof(NamedTextOrNumber))]
    [JsonSerializable(typeof(StringOrNumber))]
    [JsonSerializable(typeof(DoubleOrString))]
    [JsonSerializable(typeof(Holder))]
    public sealed partial class KB091Context : JsonSerializerContext;

    public static TheoryData<string> Resolvers => ["reflection", "a source-generated context"];

    private static JsonSerializerOptions Options(string resolver, JsonTypeClassifierFactory? classifier = null)
    {
        var options = new JsonSerializerOptions { TypeInfoResolver = resolver == "reflection" ? new DefaultJsonTypeInfoResolver() : KB091Context.Default };
        if (classifier is not null) options.TypeClassifiers.Add(classifier);
        return options;
    }

    [Theory]
    [MemberData(nameof(Resolvers))]
    public void A_factory_in_the_options_is_asked_for_each_union_and_reads_the_one_it_takes(string resolver)
    {
        var classifier = new TextClassifier();
        var options = Options(resolver, classifier);

        JsonSerializer.Deserialize<TextOrNumber>("5", options).Value.ShouldBe(5);
        JsonSerializer.Deserialize<TextOrNumber>("\"a\"", options).Value.ShouldBe(new Text("a"));
        JsonSerializer.Deserialize<StringOrNumber>("5", options).Value.ShouldBe(5);

        classifier.Asked.ShouldBe(["Union TextOrNumber(Text, Int32)", "Union StringOrNumber(String, Int32)"]);
        options.GetTypeInfo(typeof(TextOrNumber)).TypeClassifier.ShouldNotBeNull();
        options.GetTypeInfo(typeof(StringOrNumber)).TypeClassifier.ShouldBeNull();
    }

    [Theory]
    [MemberData(nameof(Resolvers))]
    public void It_reads_a_union_inside_an_object_and_an_array(string resolver)
    {
        var holder = JsonSerializer.Deserialize<Holder>("""{"One":5,"Many":["a",6]}""", Options(resolver, new TextClassifier()))!;

        holder.One.Value.ShouldBe(5);
        holder.Many.Select(item => item.Value).ShouldBe([new Text("a"), 6]);
    }

    /// <summary>A nullable case is listed as the <see cref="Nullable{T}"/> type, marked nullable, and that type is what the classifier answers.</summary>
    [Theory]
    [MemberData(nameof(Resolvers))]
    public void A_nullable_case_is_the_nullable_type(string resolver)
    {
        var classifier = new TextClassifier();
        var options = Options(resolver, classifier);

        JsonSerializer.Deserialize<MaybeTextOrNumber>("\"a\"", options).Value.ShouldBe(new Text("a"));
        JsonSerializer.Deserialize<MaybeTextOrNumber>("5", options).Value.ShouldBe(5);
        classifier.Asked.ShouldBe(["Union MaybeTextOrNumber(Nullable`1?, Int32)"]);
    }

    /// <summary>The classifier a union names is the one that runs, and the options' factory is not asked.</summary>
    [Theory]
    [MemberData(nameof(Resolvers))]
    public void The_union_s_own_classifier_comes_before_the_options(string resolver)
    {
        var classifier = new TextClassifier();
        var options = Options(resolver, classifier);

        Should.Throw<Exception>(() => JsonSerializer.Deserialize<NamedTextOrNumber>("\"a\"", options));
        JsonSerializer.Deserialize<NamedTextOrNumber>("5", options).Value.ShouldBe(5);
        classifier.Asked.ShouldBeEmpty();
    }

    /// <summary>A null is the union with no case before any classifier is asked, and a token it answers null for is refused without the text.</summary>
    [Theory]
    [MemberData(nameof(Resolvers))]
    public void A_null_is_no_case_and_an_unanswered_token_is_refused(string resolver)
    {
        var options = Options(resolver, new TextClassifier());

        JsonSerializer.Deserialize<TextOrNumber>("null", options).Value.ShouldBeNull();
        Should.Throw<JsonException>(() => JsonSerializer.Deserialize<TextOrNumber>("true", options))
              .Message.ShouldStartWith($"The custom type classifier for union type '{typeof(TextOrNumber)}' returned null for JSON token type 'True'");
    }

    /// <summary>
    /// The schema of a number names the string too where the number handling reads one, and so does the serializer:
    /// a string beside a number is then ambiguous.
    /// </summary>
    [Fact]
    public void A_number_s_schema_names_the_tokens_the_serializer_gives_it()
    {
        var plain = Options("reflection");
        var fromStrings = Options("reflection");
        fromStrings.NumberHandling = JsonNumberHandling.AllowReadingFromString;

        plain.GetJsonSchemaAsNode(typeof(int)).ToJsonString().ShouldBe("""{"type":"integer"}""");
        fromStrings.GetJsonSchemaAsNode(typeof(int))["type"]!.ToJsonString().ShouldBe("""["string","integer"]""");

        JsonSerializer.Deserialize<StringOrNumber>("\"5\"", plain).Value.ShouldBe("5");
        Should.Throw<JsonException>(() => JsonSerializer.Deserialize<StringOrNumber>("\"5\"", fromStrings))
              .Message.ShouldStartWith("JSON value type 'String' is ambiguous for union type");
    }

    /// <summary>
    /// Under named floating-point literals the schema of a double lists three strings beside the number, and the
    /// serializer gives the double the number alone: every string, <c>"NaN"</c> included, is the string case's.
    /// </summary>
    [Fact]
    public void A_named_floating_point_literal_is_in_the_schema_and_not_among_the_serializer_s_tokens()
    {
        var options = Options("reflection");
        options.NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals;

        options.GetJsonSchemaAsNode(typeof(double)).ToJsonString().ShouldBe("""{"anyOf":[{"type":"number"},{"enum":["NaN","Infinity","-Infinity"]}]}""");
        JsonSerializer.Deserialize<DoubleOrString>("\"NaN\"", options).Value.ShouldBe("NaN");
        JsonSerializer.Serialize<DoubleOrString>(double.NaN, options).ShouldBe("\"NaN\"");
    }
}
#endif
