using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.Json.Nodes;
using Json.Schema;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.OpenApi;

namespace CodoMetis.TypeKit.AspNetCore.Tests;

/// <summary>
/// A merge-patch DTO that reaches itself through a <see cref="Patch{T}"/> (#365). The patch is inlined and filled from its
/// argument's schema, which ASP.NET builds again with every transformer, the patch's included: a DTO that patches itself
/// recursed until the process died of a stack overflow while the document was made. The argument is described once below
/// the patch, and where it repeats below itself it is <c>{}</c>, as ASP.NET writes a recursive type it inlines.
/// </summary>
/// <remarks>
/// Each document is made with a watchdog that refuses a type described absurdly often, so a regression fails its test
/// rather than taking the test host down with every other test in it.
/// </remarks>
public sealed class RecursivePatchSchemaTests
{
    public sealed class SelfPatch { public Patch<SelfPatch> Child { get; init; } public Patch<string> Name { get; init; } }

    public sealed class ListPatch { public Patch<List<ListPatch>> Children { get; init; } }

    public sealed class ArrayPatch { public Patch<ArrayPatch[]> Children { get; init; } }

    public sealed class MapPatch { public Patch<Dictionary<string, MapPatch>> Children { get; init; } }

    public sealed class NullablePatch { public Patch<NullablePatch>? Child { get; init; } }

    public sealed class PingPatch { public Patch<PongPatch> Pong { get; init; } }

    public sealed class PongPatch { public Patch<PingPatch> Ping { get; init; } }

    /// <summary>A DTO only a patch holds: no body or response makes a component of it.</summary>
    public sealed class Holder { public Patch<OnlyInPatch> Node { get; init; } }

    public sealed class OnlyInPatch { public Patch<OnlyInPatch> Next { get; init; } }

    /// <summary>The same, through a list.</summary>
    public sealed class ListHolder { public Patch<List<OnlyInList>> Nodes { get; init; } }

    public sealed class OnlyInList { public Patch<List<OnlyInList>> Next { get; init; } }

    /// <summary>The cycle closes through a plain property, the patch on the far side of it.</summary>
    public sealed class Through { public Inner? Inner { get; init; } }

    public sealed class Inner { public Patch<Through> Back { get; init; } }

    /// <summary>
    /// Each body, a JSON nested three deep that it accepts, and one whose value directly below the patch is not the
    /// argument, which it refuses: that level is still described.
    /// </summary>
    private static readonly (string Path, string Valid, string Invalid)[] Bodies =
    [
        ("self", """{"child":{"child":{"name":"x","child":null}}}""", """{"child":{"name":1}}"""),
        ("list", """{"children":[{"children":[{"children":null}]}]}""", """{"children":[1]}"""),
        ("array", """{"children":[{"children":[{"children":null}]}]}""", """{"children":[1]}"""),
        ("map", """{"children":{"a":{"children":{"b":{"children":null}}}}}""", """{"children":{"a":1}}"""),
        ("nullable", """{"child":{"child":{"child":null}}}""", """{"child":1}"""),
        ("ping", """{"pong":{"ping":{"pong":null}}}""", """{"pong":{"ping":1}}"""),
        ("holder", """{"node":{"next":{"next":null}}}""", """{"node":1}"""),
        ("listHolder", """{"nodes":[{"next":[{"next":null}]}]}""", """{"nodes":[1]}"""),
        ("through", """{"inner":{"back":{"inner":{"back":null}}}}""", """{"inner":{"back":1}}"""),
    ];

    private static void Map(WebApplication app)
    {
        app.MapPatch("/recursive/self", (SelfPatch body) => Results.NoContent());
        app.MapPatch("/recursive/list", (ListPatch body) => Results.NoContent());
        app.MapPatch("/recursive/array", (ArrayPatch body) => Results.NoContent());
        app.MapPatch("/recursive/map", (MapPatch body) => Results.NoContent());
        app.MapPatch("/recursive/nullable", (NullablePatch body) => Results.NoContent());
        app.MapPatch("/recursive/ping", (PingPatch body) => Results.NoContent());
        app.MapPatch("/recursive/holder", (Holder body) => Results.NoContent());
        app.MapPatch("/recursive/listHolder", (ListHolder body) => Results.NoContent());
        app.MapPatch("/recursive/through", (Through body) => Results.NoContent());
    }

    private static Task<OpenApiJson> DocumentAsync(OpenApiSpecVersion version, string placement) =>
        ProbeHost.DocumentAsync(
            openApi =>
            {
                RecursionWatchdog.Add(openApi, type => type.DeclaringType == typeof(RecursivePatchSchemaTests));
                if (placement == "inlined by the host") openApi.CreateSchemaReferenceId = _ => null;
                openApi.AddTypeKit(typeKit => typeKit.InlineValueObjects = placement == "InlineValueObjects");
            },
            version: version,
            endpoints: Map);

    public static TheoryData<OpenApiSpecVersion, string> Hosts()
    {
        var data = new TheoryData<OpenApiSpecVersion, string>();
        foreach (var version in OpenApiVersions.Every)
        foreach (var placement in new[] { "components", "InlineValueObjects", "inlined by the host" })
            data.Add(version, placement);

        return data;
    }

    /// <summary>
    /// Every shape of the cycle makes a document, in every version and wherever schemas are placed, and each patch in it is
    /// still described as a merge-patch field.
    /// </summary>
    [Theory]
    [MemberData(nameof(Hosts))]
    public async Task A_patch_that_reaches_its_own_DTO_makes_a_document(OpenApiSpecVersion version, string placement)
    {
        var document = await DocumentAsync(version, placement);

        foreach (var (path, _, _) in Bodies)
            document.Root["paths"]?["/recursive/" + path]?["patch"].ShouldNotBeNull($"{path}: the operation is in the document");

        var self = Properties(document, "self");
        self["child"]!["description"]!.GetValue<string>().ShouldStartWith("A JSON Merge Patch field", customMessage: self.ToJsonString());
        self["name"]!["description"]!.GetValue<string>().ShouldStartWith("A JSON Merge Patch field", customMessage: self.ToJsonString());
    }

    /// <summary>
    /// A JSON Schema validator, reading the document as a client does, accepts each body nested three deep and refuses a
    /// value directly below the patch that is not the argument, wherever schemas are placed. The level that repeats is the
    /// argument's patch with nothing more said of its value, still described as a merge-patch field.
    /// </summary>
    [Theory]
    [InlineData("components")]
    [InlineData("InlineValueObjects")]
    [InlineData("inlined by the host")]
    public async Task A_recursive_patch_is_described_down_to_the_level_that_repeats(string placement)
    {
        var document = await DocumentAsync(OpenApiVersions.Default, placement);

        foreach (var (path, valid, invalid) in Bodies)
        {
            var validate = Validator(document, path);
            validate(valid).ShouldBeTrue($"{path} should accept {valid}: {Body(document, path).ToJsonString()} {document.Components.ToJsonString()}");
            validate(invalid).ShouldBeFalse($"{path} should refuse {invalid}: {Body(document, path).ToJsonString()} {document.Components.ToJsonString()}");
        }

        var repeated = document.Expand(Properties(document, "self")["child"])!["properties"]!["child"]!;
        repeated["description"]!.GetValue<string>().ShouldStartWith("A JSON Merge Patch field", customMessage: repeated.ToJsonString());
        repeated["type"].ShouldBeNull(repeated.ToJsonString());
        repeated["properties"].ShouldBeNull(repeated.ToJsonString());
    }

    private static JsonObject Properties(OpenApiJson document, string path) =>
        (document.Resolve(Body(document, path))["properties"] ?? throw new InvalidOperationException($"{path} has no properties.")).AsObject();

    private static JsonNode Body(OpenApiJson document, string path)
    {
        var operation = document.Root["paths"]!["/recursive/" + path]!["patch"]!;
        return operation["requestBody"]?["content"]?["application/json"]?["schema"]
            ?? operation["parameters"]!.AsArray().Single(parameter => parameter!["in"]!.GetValue<string>() == "body")!["schema"]!;
    }

    /// <summary>
    /// The body's schema with the document's components as its <c>$defs</c>, so references resolve as a client resolves
    /// them, recursion included (inlining them, as the other suites do, would not end).
    /// </summary>
    private static Func<string, bool> Validator(OpenApiJson document, string path)
    {
        var schema = Retarget(Body(document, path).DeepClone()).AsObject();
        schema["$schema"] = "https://json-schema.org/draft/2020-12/schema";
        schema["$defs"] = Retarget(document.Components.DeepClone());

        var validator = JsonSchema.FromText(schema.ToJsonString());
        return value =>
        {
            using var instance = JsonDocument.Parse(value);
            return validator.Evaluate(instance.RootElement).IsValid;
        };
    }

    private static JsonNode Retarget(JsonNode node)
    {
        switch (node)
        {
            case JsonObject keywords:
                foreach (var (key, child) in keywords.ToArray())
                {
                    if (key == "$ref" && child!.GetValue<string>() is var reference)
                        keywords[key] = "#/$defs/" + reference.Split('/')[^1];
                    else if (child is not null)
                        keywords[key] = Retarget(child.DeepClone());
                }
                return keywords;
            case JsonArray items:
                for (var index = 0; index < items.Count; index++)
                    if (items[index] is { } item) items[index] = Retarget(item.DeepClone());
                return items;
            default:
                return node;
        }
    }
}

/// <summary>
/// Refuses a watched type described absurdly often while a document is made, so a schema that recurses fails its test
/// instead of overflowing the stack and taking the test host down with every other test in it.
/// </summary>
internal static class RecursionWatchdog
{
    private const int Limit = 25;

    /// <summary>Added first, so it counts a schema before TypeKit's transformers ask for the next one.</summary>
    public static void Add(OpenApiOptions options, Func<Type, bool> watched)
    {
        var described = new ConcurrentDictionary<Type, int>();
        options.AddSchemaTransformer((_, context, _) =>
        {
            var type = context.JsonTypeInfo.Type;
            if (watched(type) && described.AddOrUpdate(type, 1, (_, count) => count + 1) > Limit)
                throw new InvalidOperationException($"'{type}' was described more than {Limit} times: the schema recurses.");
            return Task.CompletedTask;
        });
    }
}
