using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace CodoMetis.TypeKit.Unions.Tests;

/// <summary>
/// <c>Option</c>, both <c>Result</c> shapes, the faults and the markers refuse System.Text.Json as a case of a C# 15
/// union as they do on their own (<c>NotWireTypeTests</c>): nothing is written for one, and no document reads as one.
/// </summary>
/// <remarks>
/// <para>
/// .NET 11's serializer writes a union as its active case, with no wrapper, through the case's own converter, and
/// reads a document into the case that takes its token (issue 213). The refusing converter is therefore reached for
/// every write of such a case. A read reaches it for every token no other case takes, since a case with a converter
/// of its own may write any token (KB-073); a token another case takes as well is the serializer's ambiguity, a
/// <see cref="JsonException"/>, and a JSON <c>null</c> is the union with no case at all. In none of the three does a
/// document become an option or a result.
/// </para>
/// <para>
/// Without the converter the serializer would see no public member on an <c>Option</c> and write <c>{}</c> for the
/// case, which is what the seed of these tests shows.
/// </para>
/// </remarks>
public sealed class UnionRefusalTests
{
    private const string Secret = "s3cr3t-content";

    private static readonly Dictionary<string, Func<JsonSerializerOptions>> Resolvers = new()
    {
        ["reflection"] = () => new JsonSerializerOptions { TypeInfoResolver = new DefaultJsonTypeInfoResolver() },
        ["a source-generated context"] = () => new JsonSerializerOptions { TypeInfoResolver = RefusedCaseContext.Default },
    };

    private sealed record Declared(Type Union, object Instance, string Refused, string[] RefusedTokens, string[] AmbiguousTokens);

    private static Declared Of<TUnion>(TUnion instance, string refused, string[] refusedTokens, string[] ambiguousTokens) where TUnion : IUnion =>
        new(typeof(TUnion), instance, refused, refusedTokens, ambiguousTokens);

    /// <summary>Each union with a refused case set, the type its refusal names, and which tokens the other case takes too.</summary>
    private static readonly Dictionary<string, Declared> Unions = new()
    {
        ["an option beside a string"] = Of<OptionOrText>(Option.Some(5), "Option<Int32>", ["{}", "5", "[]", "true", """{"State":1}"""], ["\"text\""]),
        ["a result beside a number"] = Of<OutcomeOrNumber>(Result<string, string>.Success(Secret), "Result<String, String>", ["{}", "\"text\"", "[]", "true", """{"State":1}"""], ["5"]),
        ["an error-only result beside a flag"] = Of<ErrorOnlyOrFlag>(Result<string>.Error(Secret), "Result<String>", ["{}", "\"text\"", "5", "[]", """{"State":1}"""], ["true", "false"]),
        ["an option alone"] = Of<OnlyOption>(Option.Some(Secret), "Option<String>", ["{}", "\"text\"", "5", "[]", "true"], []),
    };

    public static TheoryData<string, string> Cells =>
    [
        .. from union in Unions.Keys
           from resolver in Resolvers.Keys
           select (union, resolver)
    ];

    [Theory]
    [MemberData(nameof(Cells))]
    public void Writing_the_refused_case_throws_the_refusal_and_never_its_content(string union, string resolver)
    {
        var row = Unions[union];

        var exception = Should.Throw<NotSupportedException>(() => JsonSerializer.Serialize(row.Instance, row.Union, Resolvers[resolver]()));

        exception.Message.ShouldStartWith($"{row.Refused} is ", Case.Sensitive, $"{union} under {resolver}");
        exception.Message.ShouldContain("wire type");
        Messages(exception).ShouldAllBe(message => !message.Contains(Secret));
    }

    [Theory]
    [MemberData(nameof(Cells))]
    public void No_token_reads_as_the_refused_case(string union, string resolver)
    {
        var row = Unions[union];
        var options = Resolvers[resolver]();

        foreach (var json in row.RefusedTokens)
            Should.Throw<NotSupportedException>(() => JsonSerializer.Deserialize(json, row.Union, options), $"{union} under {resolver}, reading {json}")
                  .Message.ShouldStartWith($"{row.Refused} is ", Case.Sensitive, $"{union} under {resolver}, reading {json}");

        // The serializer's own answer for a token two cases take: it asks neither.
        foreach (var json in row.AmbiguousTokens)
            Should.Throw<JsonException>(() => JsonSerializer.Deserialize(json, row.Union, options), $"{union} under {resolver}, reading {json}")
                  .Message.ShouldContain("is ambiguous for union type", Case.Sensitive, $"{union} under {resolver}, reading {json}");

        // And for a null: the union with no case, which is the serializer's for any union without a nullable case.
        ((IUnion)JsonSerializer.Deserialize("null", row.Union, options)!).Value.ShouldBeNull($"{union} under {resolver}, reading null");
    }

    public static TheoryData<string> ResolverNames => [.. Resolvers.Keys];

    /// <summary>The other case of the same union is written and read: the union is one the serializer handles, and the refusal is the case's.</summary>
    [Theory]
    [MemberData(nameof(ResolverNames))]
    public void The_case_beside_a_refused_one_is_written(string resolver)
    {
        var options = Resolvers[resolver]();

        JsonSerializer.Serialize<OptionOrText>("hello", options).ShouldBe("\"hello\"");
        JsonSerializer.Serialize<OutcomeOrNumber>(5, options).ShouldBe("5");
        JsonSerializer.Serialize(default(OptionOrText), options).ShouldBe("null");
    }

    [Theory]
    [MemberData(nameof(ResolverNames))]
    public void A_union_of_two_refused_cases_refuses_each_by_its_own_name(string resolver)
    {
        var options = Resolvers[resolver]();

        Should.Throw<NotSupportedException>(() => JsonSerializer.Serialize<OptionOrOutcome>(Option.Some(Secret), options)).Message.ShouldStartWith("Option<String> is ");
        Should.Throw<NotSupportedException>(() => JsonSerializer.Serialize<OptionOrOutcome>(Result<int, string>.Error(Secret), options)).Message.ShouldStartWith("Result<Int32, String> is ");

        // Every token is both cases': the serializer asks neither.
        foreach (var json in new[] { "{}", "\"text\"", "5", """{"State":1}""" })
            Should.Throw<JsonException>(() => JsonSerializer.Deserialize<OptionOrOutcome>(json, options), json).Message.ShouldContain("is ambiguous for union type");
    }

    [Theory]
    [MemberData(nameof(ResolverNames))]
    public void A_shape_with_a_union_property_is_refused_as_the_union_is(string resolver)
    {
        var options = Resolvers[resolver]();

        var written = Should.Throw<NotSupportedException>(() => JsonSerializer.Serialize(new Holder(Option.Some(5)), options));
        written.Message.ShouldStartWith("Option<Int32> is ");

        Should.Throw<NotSupportedException>(() => JsonSerializer.Deserialize<Holder>("""{"Value":{}}""", options)).Message.ShouldStartWith("Option<Int32> is ");
        JsonSerializer.Serialize(new Holder("hello"), options).ShouldBe("""{"Value":"hello"}""");
    }

    /// <summary>
    /// Every exported struct of the base package but <c>Patch</c>, the one wire type, beside a flag in a union: the
    /// list <c>NotWireTypeTests</c> walks, so a struct added later is refused in a union too.
    /// </summary>
    public static TheoryData<Type> RefusedStructs =>
    [
        .. typeof(Option<>).Assembly.GetExportedTypes()
                           .Where(type => type is { IsValueType: true, IsEnum: false } && type != typeof(Patch<>))
                           .Select(type => type.IsGenericTypeDefinition ? type.MakeGenericType([.. type.GetGenericArguments().Select((_, index) => index switch { 0 => typeof(string), 1 => typeof(int), _ => typeof(Guid) })]) : type)
    ];

    [Fact]
    public void The_refused_structs_are_found() => RefusedStructs.Count.ShouldBeGreaterThanOrEqualTo(9, "Option, both results, three faults and the three markers");

    [Theory]
    [MemberData(nameof(RefusedStructs))]
    public void Every_refused_struct_refuses_as_a_union_case(Type refused)
    {
        var union = typeof(Beside<>).MakeGenericType(refused);
        var options = Resolvers["reflection"]();
        var instance = Activator.CreateInstance(union, Activator.CreateInstance(refused))!;

        options.GetTypeInfo(union).UnionCases.Select(@case => @case.CaseType).ShouldBe([refused, typeof(bool)]);

        Should.Throw<NotSupportedException>(() => JsonSerializer.Serialize(instance, union, options), refused.ToString()).Message.ShouldContain("wire type");

        foreach (var json in new[] { "{}", "\"text\"", "5", "[]", """{"State":1}""" })
            Should.Throw<NotSupportedException>(() => JsonSerializer.Deserialize(json, union, options), $"{refused}, reading {json}").Message.ShouldContain("wire type");

        Should.Throw<JsonException>(() => JsonSerializer.Deserialize("true", union, options), refused.ToString()).Message.ShouldContain("is ambiguous for union type");
    }

    /// <summary>
    /// A closed hierarchy with <c>InferClosedTypePolymorphism</c> writes its types with a discriminator the serializer
    /// infers. An option on one of them is refused as on any shape, and the type without one is written.
    /// </summary>
    [Theory]
    [MemberData(nameof(ResolverNames))]
    public void A_closed_hierarchy_with_an_option_property_is_refused_where_the_option_is(string resolver)
    {
        var options = Resolvers[resolver]();

        foreach (var note in new[] { Option.Some(Secret), Option.None<string>() })
        {
            var exception = Should.Throw<NotSupportedException>(() => JsonSerializer.Serialize<Event>(new Created(1, note), options));
            exception.Message.ShouldStartWith("Option<String> is ");
            Messages(exception).ShouldAllBe(message => !message.Contains(Secret));
        }

        Should.Throw<NotSupportedException>(() => JsonSerializer.Deserialize<Event>("""{"$type":"Created","Id":1,"Note":{}}""", options)).Message.ShouldStartWith("Option<String> is ");
        Should.Throw<NotSupportedException>(() => JsonSerializer.Deserialize<Event>("""{"$type":"Created","Id":1,"Note":"text"}""", options)).Message.ShouldStartWith("Option<String> is ");

        JsonSerializer.Serialize<Event>(new Deleted(1), options).ShouldBe("""{"$type":"Deleted","Id":1}""");
        JsonSerializer.Deserialize<Event>("""{"$type":"Deleted","Id":1}""", options).ShouldBe(new Deleted(1));
    }

    /// <summary>The one gap, as on any shape (<c>NotWireTypeTests</c>): a property absent from the document reaches no converter.</summary>
    [Theory]
    [MemberData(nameof(ResolverNames))]
    public void In_a_closed_hierarchy_an_absent_option_is_left_none(string resolver) =>
        JsonSerializer.Deserialize<Event>("""{"$type":"Created","Id":1}""", Resolvers[resolver]()).ShouldBeOfType<Created>().Note.IsNone().ShouldBeTrue();

    private static IEnumerable<string> Messages(Exception exception)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException) yield return current.Message;
    }
}
