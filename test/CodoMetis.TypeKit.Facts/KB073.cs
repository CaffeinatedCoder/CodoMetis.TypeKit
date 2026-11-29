// C# 15 unions and System.Text.Json's support for them are .NET 11's: the net10.0 run has nothing to observe.
#if NET11_0_OR_GREATER
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace CodoMetis.TypeKit.Facts;

/// <summary>
/// design/knowledge/KB-073: System.Text.Json reads a union by the JSON token each case takes, and a case with a
/// converter of its own takes every token. So such a case is read only from a token no other case takes, and a token
/// another case takes as well is refused as ambiguous, where the same union over built-in types reads both.
/// </summary>
public sealed class KB073
{
    [JsonConverter(typeof(TextConverter))]
    public readonly record struct Text(string Value);

    public sealed class TextConverter : JsonConverter<Text>
    {
        public override Text Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => new(reader.GetString()!);

        public override void Write(Utf8JsonWriter writer, Text value, JsonSerializerOptions options) => writer.WriteStringValue(value.Value);
    }

    public union TextOrNumber(Text, int);

    public union StringOrNumber(string, int);

    private static readonly JsonSerializerOptions Options = new() { TypeInfoResolver = new DefaultJsonTypeInfoResolver() };

    [Fact]
    public void A_union_is_written_as_its_case_with_no_wrapper_and_a_union_without_a_case_as_null()
    {
        JsonSerializer.Serialize<TextOrNumber>(new Text("a"), Options).ShouldBe("\"a\"");
        JsonSerializer.Serialize<TextOrNumber>(5, Options).ShouldBe("5");
        JsonSerializer.Serialize(default(TextOrNumber), Options).ShouldBe("null");
        JsonSerializer.Deserialize<TextOrNumber>("null", Options).Value.ShouldBeNull();
    }

    [Fact]
    public void Over_built_in_types_each_token_reads_its_case()
    {
        JsonSerializer.Deserialize<StringOrNumber>("\"a\"", Options).Value.ShouldBe("a");
        JsonSerializer.Deserialize<StringOrNumber>("5", Options).Value.ShouldBe(5);
        Should.Throw<JsonException>(() => JsonSerializer.Deserialize<StringOrNumber>("true", Options)).Message.ShouldContain("JSON token type 'True' is not supported for union type");
    }

    [Fact]
    public void A_case_with_a_converter_takes_every_token_so_another_case_s_token_is_ambiguous()
    {
        JsonSerializer.Deserialize<TextOrNumber>("\"a\"", Options).Value.ShouldBe(new Text("a"));

        Should.Throw<JsonException>(() => JsonSerializer.Deserialize<TextOrNumber>("5", Options))
              .Message.ShouldStartWith($"JSON value type 'Number' is ambiguous for union type '{typeof(TextOrNumber)}' because multiple case types can use this value type.");

        // A token no other case takes goes to the case with the converter, whatever its kind, and the converter answers for it.
        Should.Throw<JsonException>(() => JsonSerializer.Deserialize<TextOrNumber>("true", Options))
              .Message.ShouldStartWith($"The JSON value could not be converted to {typeof(Text)}.");
    }
}
#endif
