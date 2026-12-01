// C# 15 unions and ASP.NET Core 11's description of them are .NET 11's: the net10.0 run has nothing to describe.
#if NET11_0_OR_GREATER
using System.Collections.Concurrent;
using CodoMetis.TypeKit.Generators.Probes;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.OpenApi;

namespace CodoMetis.TypeKit.AspNetCore.Tests.Net11;

// Unions declared in this project, which the fabric weaves, each beside the same union over what its cases wrap. No
// XML comments: ASP.NET would publish one as the union's description, where the control has none.

// A value object over a Guid beside a number.
public union IdOrCount(ProbeId, int);

// A validated value object over a string beside a number.
public union CodeOrCount(ProbeCode, int);

// Two value objects, a record class over a string and a struct over a number.
public union LabelOrAmount(ProbeLabel, ProbeAmount);

// Two value objects no other position of the document names, so neither has a component made elsewhere.
public union ArticleOrMoney(ProbeArticle, ProbeMoney);

// A value object beside a closed set.
public union NameOrStatus(ProbeName, ProbeStatus);

// A union as a case of another.
public union NestedArticleOrMoney(ArticleOrMoney, bool);

// A nullable value-object case, which System.Text.Json's schema exporter cannot describe (KB-078).
public union MaybeIdOrText(ProbeId?, string);

public union GuidOrCount(Guid, int);

public union TextOrCount(string, int);

public union TextOrDecimal(string, decimal);

public union NestedTextOrDecimal(TextOrDecimal, bool);

// A union as a property, a nullable property and a list's element.
public sealed record UnionHolder(ArticleOrMoney Value, ArticleOrMoney? Maybe, List<ArticleOrMoney> Items);

public sealed record ControlUnionHolder(TextOrDecimal Value, TextOrDecimal? Maybe, List<TextOrDecimal> Items);

/// <summary>
/// An endpoint that returns or takes a C# 15 union whose cases include a value object or a closed set is described as
/// the same union over what the cases wrap: an <c>anyOf</c> whose branch for a value object is its wrapped type's
/// schema, for a closed set the string enum of its members, and for a value object the host describes, that
/// description (issues 272 and 321), with value objects as components and inlined.
/// </summary>
/// <remarks>
/// ASP.NET Core 11 describes a union as an <c>anyOf</c> of one branch per case, in the order of the cases, and hands
/// the union's schema to the schema transformers but none of its branches. A case was left as the exporter writes a
/// type with a converter of its own, <c>{}</c>, which accepts anything: inlined always, and as a component unless
/// another position of the document had made that component already (issue 321).
/// </remarks>
public sealed class UnionResponseTests
{
    private sealed record Row(string Probe, string Control);

    /// <summary>Each union over value objects and its control, by the path of each endpoint.</summary>
    private static readonly Dictionary<string, Row> Unions = new()
    {
        ["a value object over a Guid beside a number"] = new("/unions/id-or-count", "/controls/guid-or-count"),
        ["a validated value object beside a number"] = new("/unions/code-or-count", "/controls/text-or-count"),
        ["a value object over a string beside one over a number"] = new("/unions/label-or-amount", "/controls/text-or-decimal"),
        ["two value objects with no component elsewhere"] = new("/unions/article-or-money", "/controls/text-or-decimal"),
        ["a union as a case of another"] = new("/unions/nested", "/controls/nested"),
    };

    private static void Map(WebApplication app)
    {
        app.MapGet("/unions/id-or-count", () => (IdOrCount)5);
        app.MapGet("/unions/code-or-count", () => (CodeOrCount)5);
        app.MapGet("/unions/label-or-amount", () => (LabelOrAmount)ProbeAmount.From(1.5m));
        app.MapGet("/unions/article-or-money", () => (ArticleOrMoney)ProbeMoney.From(1.5m));
        app.MapGet("/unions/name-or-status", () => (NameOrStatus)ProbeStatus.Open);
        app.MapGet("/unions/nested", () => (NestedArticleOrMoney)true);
        app.MapPost("/unions/holder", (UnionHolder holder) => 0);
        app.MapGet("/controls/guid-or-count", () => (GuidOrCount)5);
        app.MapGet("/controls/text-or-count", () => (TextOrCount)5);
        app.MapGet("/controls/text-or-decimal", () => (TextOrDecimal)1.5m);
        app.MapGet("/controls/nested", () => (NestedTextOrDecimal)true);
        app.MapPost("/controls/holder", (ControlUnionHolder holder) => 0);
    }

    private static readonly ConcurrentDictionary<(OpenApiSpecVersion, bool), Task<OpenApiJson>> Documents = new();

    private static Task<OpenApiJson> DocumentAsync(OpenApiSpecVersion version, bool inline) =>
        Documents.GetOrAdd((version, inline), static key => ProbeHost.DocumentAsync(
            openApi => openApi.AddTypeKit(typeKit => typeKit.InlineValueObjects = key.Item2), version: key.Item1, endpoints: Map));

    private static IEnumerable<(OpenApiSpecVersion Version, bool Inline)> Settings =>
        OpenApiVersions.V3.SelectMany(version => new[] { (version, false), (version, true) });

    public static TheoryData<string, OpenApiSpecVersion, bool> Cells()
    {
        var data = new TheoryData<string, OpenApiSpecVersion, bool>();
        foreach (var union in Unions.Keys)
        foreach (var (version, inline) in Settings)
            data.Add(union, version, inline);

        return data;
    }

    public static TheoryData<OpenApiSpecVersion, bool> VersionsAndReferences => new(Settings);

    [Theory]
    [MemberData(nameof(Cells))]
    public async Task Each_case_is_described_as_the_same_union_over_the_wrapped_types_describes_it(string union, OpenApiSpecVersion version, bool inline)
    {
        var document = await DocumentAsync(version, inline);
        var row = Unions[union];

        var probe = Branches(document, Union(document, row.Probe));
        var control = Branches(document, Union(document, row.Control));

        probe.Count.ShouldBe(control.Count, union);
        for (var i = 0; i < probe.Count; i++)
            document.Expand(probe[i])!.ShouldDescribeTheSameAs(document.Expand(control[i])!, $"{union}, case {i}");

        if (inline) Union(document, row.Probe).ToJsonString().ShouldNotContain("Probe", customMessage: $"'{union}' refers to a value object's component");
    }

    /// <summary>A union as a request's property, a nullable property and a list's element, each with its cases described.</summary>
    [Theory]
    [MemberData(nameof(VersionsAndReferences))]
    public async Task A_union_in_a_body_s_properties_is_described_as_the_same_union_over_the_wrapped_types(OpenApiSpecVersion version, bool inline)
    {
        var document = await DocumentAsync(version, inline);

        var probe = document.Resolve(document.Request("/unions/holder", "post"));
        var control = document.Resolve(document.Request("/controls/holder", "post"));

        document.Expand(probe)!.ShouldDescribeTheSameAs(document.Expand(control)!);
    }

    [Theory]
    [MemberData(nameof(VersionsAndReferences))]
    public async Task A_closed_set_case_is_the_string_enum_of_its_members(OpenApiSpecVersion version, bool inline)
    {
        var document = await DocumentAsync(version, inline);
        var branches = Branches(document, Union(document, "/unions/name-or-status"));

        document.Expand(branches[0])!.ShouldDescribeTheSameAs(JsonNode.Parse("""{"type":"string"}""")!, "the value object");
        document.Expand(branches[1])!.ShouldDescribeTheSameAs(JsonNode.Parse("""{"enum":["Open","Shipped","Cancelled"],"type":"string"}""")!, "the closed set");
    }

    /// <summary>A value object the host describes in its JSON options is described so as a case too.</summary>
    [Theory]
    [MemberData(nameof(VersionsAndReferences))]
    public async Task A_case_the_host_describes_carries_its_description(OpenApiSpecVersion version, bool inline)
    {
        var range = new JsonObject { ["type"] = "number", ["minimum"] = 0, ["maximum"] = 10 };
        var document = await ProbeHost.DocumentAsync(
            openApi => openApi.AddTypeKit(typeKit => typeKit.InlineValueObjects = inline),
            json => json.SerializerOptions.Converters.Add(new JsonSchemaDescriptions().Describe<ProbeMoney>(JsonSchemaDescription.Of(range))),
            version,
            endpoints: Map);

        document.Expand(Branches(document, Union(document, "/unions/article-or-money"))[1])!.ShouldDescribeTheSameAs(range);
    }

    /// <summary>
    /// A nullable value-object case fails the document in System.Text.Json's exporter, before any transformer runs, with
    /// TypeKit or without (KB-078). The README says so; this fails once a runtime describes the case, and the README
    /// changes with it.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_nullable_value_object_case_fails_the_document_in_the_exporter(bool typeKit)
    {
        var exception = await Should.ThrowAsync<InvalidOperationException>(() => ProbeHost.DocumentAsync(
            openApi => { if (typeKit) openApi.AddTypeKit(); },
            endpoints: app => app.MapGet("/unions/maybe", () => (MaybeIdOrText)"a")));

        exception.ToString().ShouldContain("System.Text.Json.Schema.JsonSchemaExporter");
    }

    private static JsonNode Union(OpenApiJson document, string path) => document.Resolve(document.Response(path, "get"));

    private static JsonArray Branches(OpenApiJson document, JsonNode union) =>
        union["anyOf"]?.AsArray() ?? throw new InvalidOperationException($"No anyOf in {union.ToJsonString()}");
}
#endif
