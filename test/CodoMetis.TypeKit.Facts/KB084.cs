using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace CodoMetis.TypeKit.Facts;

/// <summary>
/// design/knowledge/KB-084: System.Text.Json 11 closes an open generic converter that <c>[JsonConverter]</c> names on
/// a generic type over the type's own arguments, in the reflection resolver and in the source generator; System.Text.Json
/// 10 refuses it at run time. The generator needs the converter accessible from the context, or it reports SYSLIB1220
/// and generates no metadata for the type (spikes/OpenGenericPatchConverter).
/// </summary>
public sealed partial class KB084
{
    [JsonConverter(typeof(BoxConverter<>))]
    public readonly record struct Box<T>(T Content);

    public sealed class BoxConverter<T> : JsonConverter<Box<T>>
    {
        public override Box<T> Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            reader.Read();
            var content = JsonSerializer.Deserialize<T>(ref reader, options)!;
            reader.Read();
            return new(content);
        }

        public override void Write(Utf8JsonWriter writer, Box<T> value, JsonSerializerOptions options)
        {
            writer.WriteStartArray();
            JsonSerializer.Serialize(writer, value.Content, options);
            writer.WriteEndArray();
        }
    }

    private static readonly JsonSerializerOptions Reflection = new() { TypeInfoResolver = new DefaultJsonTypeInfoResolver() };

#if NET11_0_OR_GREATER
    [Fact]
    public void The_reflection_resolver_closes_the_open_converter_over_the_type_s_arguments()
    {
        JsonSerializer.Serialize(new Box<int>(3), Reflection).ShouldBe("[3]");
        JsonSerializer.Serialize(new Box<string>("a"), Reflection).ShouldBe("""["a"]""");
        JsonSerializer.Deserialize<Box<int>>("[3]", Reflection).Content.ShouldBe(3);
    }

    public sealed record Holder(Box<int> Count);

    // Only on net11.0: there the generator closes the converter; on net10.0 it refuses it (SYSLIB1220), an error here.
    [JsonSerializable(typeof(Holder))]
    [JsonSerializable(typeof(int))]
    private sealed partial class KB084Context : JsonSerializerContext;

    [Fact]
    public void The_source_generator_closes_it_too()
    {
        JsonSerializer.Serialize(new Holder(new Box<int>(3)), KB084Context.Default.Holder).ShouldBe("""{"Count":[3]}""");
        JsonSerializer.Deserialize("""{"Count":[3]}""", KB084Context.Default.Holder)!.Count.Content.ShouldBe(3);
    }
#else
    [Fact]
    public void System_Text_Json_10_refuses_an_open_generic_converter()
    {
        Should.Throw<Exception>(() => JsonSerializer.Serialize(new Box<int>(3), Reflection)).Message.ShouldContain("ContainsGenericParameters");
    }
#endif
}
