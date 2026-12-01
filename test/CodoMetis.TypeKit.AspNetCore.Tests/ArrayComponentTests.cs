using CodoMetis.TypeKit.Generators.Probes;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.OpenApi;

namespace CodoMetis.TypeKit.AspNetCore.Tests;

/// <summary>
/// A list or an array of value objects, as a body, a response and a generic type's argument, is described as the same
/// collection of the wrapped type, and a generic type over it is named as over the wrapped type (issue 317).
/// </summary>
/// <remarks>
/// A list or an array on its own stays inline on both lines. As a type argument it is part of the generic type's
/// component name: <c>ArrayPageOfArrayOfProbeId</c> on ASP.NET Core 11, which composes <c>ArrayOf</c> and the element's
/// name, and <c>ArrayPageOfProbeId[]</c> on ASP.NET Core 10, beside <c>ArrayPageOfArrayOfGuid</c> and
/// <c>ArrayPageOfGuid[]</c>.
/// </remarks>
public sealed class ArrayComponentTests
{
    public sealed record ArrayPage<T>(T Items, int Total);

    public static TheoryData<OpenApiSpecVersion, bool> Rows => new(OpenApiVersions.V3.SelectMany(version => new[] { (version, false), (version, true) }));

    private static Task<OpenApiJson> DocumentAsync(OpenApiSpecVersion version, bool inline) => ProbeHost.DocumentAsync(
        openApi => openApi.AddTypeKit(typeKit => typeKit.InlineValueObjects = inline),
        version: version,
        endpoints: app =>
        {
            app.MapPost("/arrays/list", (List<ProbeId> ids) => ids);
            app.MapPost("/arrays/array", (ProbeId[] ids) => ids);
            app.MapPost("/arrays/guid-list", (List<Guid> ids) => ids);
            app.MapPost("/arrays/guid-array", (Guid[] ids) => ids);
            app.MapPost("/arrays/page-array", (ArrayPage<ProbeId[]> page) => page);
            app.MapPost("/arrays/page-list", (ArrayPage<List<ProbeId>> page) => page);
            app.MapPost("/arrays/guid-page-array", (ArrayPage<Guid[]> page) => page);
            app.MapPost("/arrays/guid-page-list", (ArrayPage<List<Guid>> page) => page);
            app.MapGet("/arrays/ok", () => TypedResults.Ok(new[] { ProbeId.From(Guid.Empty) }));
            app.MapGet("/arrays/guid-ok", () => TypedResults.Ok(new[] { Guid.Empty }));
        });

    [Theory]
    [MemberData(nameof(Rows))]
    public async Task A_list_or_an_array_of_value_objects_is_the_wrapped_type_s(OpenApiSpecVersion version, bool inline)
    {
        var document = await DocumentAsync(version, inline);

        foreach (var (probe, control) in new[] { ("list", "guid-list"), ("array", "guid-array") })
        {
            Expanded(document, document.Request($"/arrays/{probe}", "post")).ShouldDescribeTheSameAs(Expanded(document, document.Request($"/arrays/{control}", "post")), $"{probe}, the body");
            Expanded(document, document.Response($"/arrays/{probe}", "post")).ShouldDescribeTheSameAs(Expanded(document, document.Response($"/arrays/{control}", "post")), $"{probe}, the response");
            document.Request($"/arrays/{probe}", "post")["type"]!.GetValue<string>().ShouldBe("array", "a list or an array on its own stays inline");
        }

        Expanded(document, document.Response("/arrays/ok", "get")).ShouldDescribeTheSameAs(Expanded(document, document.Response("/arrays/guid-ok", "get")), "Ok<ProbeId[]>");
    }

    [Theory]
    [MemberData(nameof(Rows))]
    public async Task A_generic_type_over_a_list_or_an_array_of_value_objects_is_named_and_described_as_over_the_wrapped_type(OpenApiSpecVersion version, bool inline)
    {
        var document = await DocumentAsync(version, inline);

#if NET11_0_OR_GREATER
        (string Probe, string Control)[] names = [("ArrayPageOfArrayOfProbeId", "ArrayPageOfArrayOfGuid"), ("ArrayPageOfListOfProbeId", "ArrayPageOfListOfGuid")];
#else
        (string Probe, string Control)[] names = [("ArrayPageOfProbeId[]", "ArrayPageOfGuid[]"), ("ArrayPageOfListOfProbeId", "ArrayPageOfListOfGuid")];
#endif
        string[] paths = ["page-array", "page-list"];
        for (var i = 0; i < names.Length; i++)
        {
            document.Request($"/arrays/{paths[i]}", "post").ShouldDescribeTheSameAs(JsonNode.Parse($$"""{"$ref":"#/components/schemas/{{names[i].Probe}}"}""")!);
            document.Request($"/arrays/guid-{paths[i]}", "post").ShouldDescribeTheSameAs(JsonNode.Parse($$"""{"$ref":"#/components/schemas/{{names[i].Control}}"}""")!);
            document.Expand(document.Component(names[i].Probe))!.ShouldDescribeTheSameAs(document.Expand(document.Component(names[i].Control))!, names[i].Probe);
        }
    }

    private static JsonNode Expanded(OpenApiJson document, JsonNode schema) => document.Expand(schema)!;
}
