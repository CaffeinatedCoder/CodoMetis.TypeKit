// C# 15 unions and System.Text.Json's support for them are .NET 11's: the net10.0 run has nothing to observe.
#if NET11_0_OR_GREATER
using System.Text.Json.Schema;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace CodoMetis.TypeKit.Facts;

/// <summary>
/// design/knowledge/KB-078: System.Text.Json's schema exporter throws for a union with a nullable case whose struct has a
/// converter of its own, so ASP.NET Core 11 cannot describe an endpoint that returns or takes one. The same case without
/// the nullable, and a nullable struct without a converter, are exported.
/// </summary>
public sealed class KB078
{
    [JsonConverter(typeof(TextConverter))]
    public readonly record struct Text(string Value);

    public readonly record struct Plain(int Number);

    public sealed class TextConverter : JsonConverter<Text>
    {
        public override Text Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => new(reader.GetString()!);

        public override void Write(Utf8JsonWriter writer, Text value, JsonSerializerOptions options) => writer.WriteStringValue(value.Value);
    }

    public union MaybeTextOrString(Text?, string);

    public union TextOrString(Text, string);

    public union MaybePlainOrString(Plain?, string);

    private static readonly JsonSerializerOptions Options = new() { TypeInfoResolver = new DefaultJsonTypeInfoResolver() };

    [Fact]
    public void A_nullable_case_with_a_converter_of_its_own_throws_in_the_exporter() =>
        Should.Throw<InvalidOperationException>(() => Options.GetJsonSchemaAsNode(typeof(MaybeTextOrString)))
              .Message.ShouldBe("Operation is not valid due to the current state of the object.");

    [Fact]
    public void The_same_case_not_nullable_is_exported_as_any_value() =>
        Options.GetJsonSchemaAsNode(typeof(TextOrString)).ToJsonString().ShouldBe("""{"anyOf":[true,{"type":["string","null"]}]}""");

    [Fact]
    public void A_nullable_case_without_a_converter_is_exported() =>
        Options.GetJsonSchemaAsNode(typeof(MaybePlainOrString)).ToJsonString()
               .ShouldBe("""{"anyOf":[{"type":["object","null"],"properties":{"Number":{"type":"integer"}}},{"type":["string","null"]}]}""");

    [Fact]
    public void The_nullable_struct_alone_is_exported() =>
        Options.GetJsonSchemaAsNode(typeof(Text?)).ToJsonString().ShouldBe("true");
}
#endif
