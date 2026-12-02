using System.Text.Json;
using System.Text.Json.Serialization;
using CodoMetis.TypeKit.ValueObjects;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;
using Microsoft.Extensions.DependencyInjection;

namespace CodoMetis.TypeKit.AspNetCore.Tests;

// Wrapped types whose schema says what it is through alternatives alone: a polymorphic class on every target,
// and on .NET 11 a C# 15 union. Neither has a type or values of its own to put a null into (#368).

[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
[JsonDerivedType(typeof(CombinedCircle), "circle")]
[JsonDerivedType(typeof(CombinedSquare), "square")]
public abstract class CombinedShape;

public sealed class CombinedCircle : CombinedShape
{
    public double Radius { get; init; }
}

public sealed class CombinedSquare : CombinedShape
{
    public double Side { get; init; }
}

/// <summary>A record class over the polymorphic class: a nullable reference in a property.</summary>
public sealed partial record CombinedShapeRef : IValue<CombinedShape>;

public sealed record CombinedShapeReply(CombinedShapeRef? Shape);

#if NET11_0_OR_GREATER
public union CombinedIntOrFlag(int, bool);

/// <summary>A struct over the union: a <c>Nullable&lt;T&gt;</c> in a property.</summary>
public readonly partial record struct CombinedSelection : IValue<CombinedIntOrFlag>;

public sealed record CombinedSelectionReply(CombinedSelection? Selection, List<CombinedSelection?> Selections);
#endif

/// <summary>
/// A nullable value object over a type described by <c>anyOf</c> or <c>oneOf</c> alone admits null wherever the
/// host puts the schema (#368, decision 36). Inlined by the host, the null was added to a type and to values the
/// schema does not have, and the document refused the <c>null</c> the endpoint writes.
/// </summary>
public sealed class NullableCombinedSchemaTests
{
    public static TheoryData<OpenApiSpecVersion, string> Settings()
    {
        var data = new TheoryData<OpenApiSpecVersion, string>();
        foreach (var version in OpenApiVersions.V3)
        foreach (var placement in (string[])["components", "value objects inlined", "everything inlined"])
            data.Add(version, placement);

        return data;
    }

    private static Task<OpenApiJson> DocumentAsync(OpenApiSpecVersion version, string placement, Action<WebApplication> endpoints) =>
        ProbeHost.DocumentAsync(
            openApi =>
            {
                if (placement == "everything inlined") openApi.CreateSchemaReferenceId = _ => null;
                openApi.AddTypeKit(typeKit => typeKit.InlineValueObjects = placement == "value objects inlined");
            },
            version: version,
            endpoints: endpoints);

    private static void ShouldJudge(OpenApiJson document, OpenApiSpecVersion version, JsonNode schema, string[] accepted, string[] refused)
    {
        var judge = PatchSchemaTests.Validator(document, schema, version);

        judge("null").ShouldBeTrue($"should accept null: {schema.ToJsonString()}");
        foreach (var value in accepted) judge(value).ShouldBeTrue($"should accept {value}: {schema.ToJsonString()}");
        foreach (var value in refused) judge(value).ShouldBeFalse($"should refuse {value}: {schema.ToJsonString()}");
    }

    /// <summary>
    /// A property alone: the element of a list of a nullable reference type has no null in ASP.NET's own
    /// description (a <c>List&lt;string?&gt;</c> is of strings), which the value object follows. And not with
    /// everything inlined, where ASP.NET cannot describe a polymorphic type at all: its derived types need a name.
    /// </summary>
    [Theory]
    [MemberData(nameof(Settings))]
    public async Task A_nullable_value_object_over_a_polymorphic_class_admits_null(OpenApiSpecVersion version, string placement)
    {
        if (placement == "everything inlined") return;

        var document = await DocumentAsync(version, placement, app => app.MapGet("/shape", () => new CombinedShapeReply(null)));
        var properties = document.Resolve(document.Response("/shape", "get"))["properties"]!;

        string[] accepted = ["""{"kind":"circle","radius":1.5}""", """{"kind":"square","side":2}"""];
        string[] refused = ["5", "\"circle\""];

        ShouldJudge(document, version, properties["shape"]!, accepted, refused);
    }

#if NET11_0_OR_GREATER
    [Theory]
    [MemberData(nameof(Settings))]
    public async Task A_nullable_value_object_over_a_union_admits_null(OpenApiSpecVersion version, string placement)
    {
        var document = await DocumentAsync(version, placement, app => app.MapGet("/choice", () => new CombinedSelectionReply(null, [null])));
        var properties = document.Resolve(document.Response("/choice", "get"))["properties"]!;

        ShouldJudge(document, version, properties["selection"]!, ["5", "true"], ["{}", "[]"]);
        ShouldJudge(document, version, properties["selections"]!["items"]!, ["5", "true"], ["{}", "[]"]);
    }
#endif
}
