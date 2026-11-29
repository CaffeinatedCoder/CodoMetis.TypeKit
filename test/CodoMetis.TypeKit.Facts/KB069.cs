// C# 15 unions and System.Text.Json's support for them are .NET 11's: the net10.0 run has nothing to observe.
#if NET11_0_OR_GREATER
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace CodoMetis.TypeKit.Facts;

/// <summary>
/// design/knowledge/KB-069: System.Text.Json's reflection resolver takes a union's cases from the union's public
/// constructors and skips a parameter type marked <c>[CompilerGenerated]</c>, so such a type is no case: it is not
/// written, and its token is not read. A source-generated context lists it.
/// </summary>
public sealed partial class KB069
{
    public readonly record struct Written(string Text);

    [CompilerGenerated]
    public readonly record struct Marked(string Text);

    public union WrittenOrNumber(Written, int);

    public union MarkedOrNumber(Marked, int);

    [JsonSerializable(typeof(MarkedOrNumber))]
    public sealed partial class Context : JsonSerializerContext;

    private static readonly JsonSerializerOptions Reflection = new() { TypeInfoResolver = new DefaultJsonTypeInfoResolver() };

    private static Type[] Cases(JsonTypeInfo union) => [.. union.UnionCases.Select(@case => @case.CaseType)];

    [Fact]
    public void Under_reflection_a_compiler_generated_type_is_no_case()
    {
        Cases(Reflection.GetTypeInfo(typeof(WrittenOrNumber))).ShouldBe([typeof(Written), typeof(int)]);
        Cases(Reflection.GetTypeInfo(typeof(MarkedOrNumber))).ShouldBe([typeof(int)]);

        JsonSerializer.Serialize<WrittenOrNumber>(new Written("a"), Reflection).ShouldBe("""{"Text":"a"}""");
        Should.Throw<JsonException>(() => JsonSerializer.Serialize<MarkedOrNumber>(new Marked("a"), Reflection))
              .Message.ShouldStartWith($"The runtime type '{typeof(Marked)}' is not supported by union type '{typeof(MarkedOrNumber)}'.");
        Should.Throw<JsonException>(() => JsonSerializer.Deserialize<MarkedOrNumber>("""{"Text":"a"}""", Reflection))
              .Message.ShouldStartWith($"JSON token type 'StartObject' is not supported for union type '{typeof(MarkedOrNumber)}'.");
    }

    [Fact]
    public void A_source_generated_context_lists_it()
    {
        Cases(Context.Default.MarkedOrNumber).ShouldBe([typeof(Marked), typeof(int)]);
        JsonSerializer.Serialize<MarkedOrNumber>(new Marked("a"), Context.Default.MarkedOrNumber).ShouldBe("""{"Text":"a"}""");
        JsonSerializer.Deserialize("""{"Text":"a"}""", Context.Default.MarkedOrNumber).Value.ShouldBe(new Marked("a"));
    }
}
#endif
