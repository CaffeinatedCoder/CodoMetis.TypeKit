using System.Text.Json;
using System.Text.Json.Serialization;
using CodoMetis.TypeKit.Generators.Probes;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;
using Microsoft.Extensions.DependencyInjection;

namespace CodoMetis.TypeKit.AspNetCore.Tests;

/// <summary>
/// A property that names a converter of its own for a value object or a closed set, which says nothing of its
/// schema (#369). The serializer runs the property's converter before the type's (decision 73), so the property
/// is not what the generated converter writes: it was described as the wrapped type all the same, and the body the
/// endpoint writes failed its own document.
/// </summary>
public sealed class PropertyConverterSchemaTests
{
    /// <summary>Writes a count as whether there is any, a JSON boolean, and says nothing of its schema.</summary>
    public sealed class CountAsFlag : JsonConverter<ProbeCount>
    {
        public override ProbeCount Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => ProbeCount.From(reader.GetBoolean() ? 1 : 0);

        public override void Write(Utf8JsonWriter writer, ProbeCount value, JsonSerializerOptions options) => writer.WriteBooleanValue(value.Value > 0);
    }

    /// <summary>Writes a closed set's member as its position, a JSON number, and says nothing of its schema.</summary>
    public sealed class StatusAsNumber : JsonConverter<ProbeStatus>
    {
        public override ProbeStatus Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => ProbeStatus.All[reader.GetInt32()];

        public override void Write(Utf8JsonWriter writer, ProbeStatus value, JsonSerializerOptions options) => writer.WriteNumberValue(ProbeStatus.All.ToList().IndexOf(value));
    }

    public sealed record Stock(
        [property: JsonConverter(typeof(CountAsFlag))] ProbeCount Available,
        ProbeCount Plain,
        [property: JsonConverter(typeof(CountAsFlag))] ProbeCount? Maybe,
        [property: JsonConverter(typeof(StatusAsNumber))] ProbeStatus Status,
        ProbeStatus PlainStatus);

    private static readonly Stock Written = new(ProbeCount.From(1), ProbeCount.From(2), ProbeCount.From(0), ProbeStatus.All[0], ProbeStatus.All[0]);

    public static TheoryData<OpenApiSpecVersion, string> Settings()
    {
        var data = new TheoryData<OpenApiSpecVersion, string>();
        foreach (var version in OpenApiVersions.V3)
        foreach (var placement in (string[])["components", "value objects inlined", "everything inlined"])
            data.Add(version, placement);

        return data;
    }

    /// <summary>
    /// Decision 95's input class: document version × where the host puts a schema. The body the endpoint writes is
    /// judged by the document's schema for the response, property by property: each converted property takes what
    /// its converter wrote, and its neighbour of the same type, with no converter, is the wrapped type's still.
    /// </summary>
    [Theory]
    [MemberData(nameof(Settings))]
    public async Task A_property_s_own_converter_is_not_described_as_the_wrapped_type(OpenApiSpecVersion version, string placement)
    {
        await using var host = await ProbeHost.StartAsync(
            openApi =>
            {
                if (placement == "everything inlined") openApi.CreateSchemaReferenceId = _ => null;
                openApi.AddTypeKit(typeKit => typeKit.InlineValueObjects = placement == "value objects inlined");
            },
            version: version,
            endpoints: app => app.MapGet("/stock", () => Written));

        var document = await host.DocumentAsync();
        var body = JsonNode.Parse(JsonSerializer.Serialize(Written, new JsonSerializerOptions(JsonSerializerDefaults.Web)))!;
        var properties = document.Resolve(document.Response("/stock", "get"))["properties"]!;

        body.ToJsonString().ShouldBe("""{"available":true,"plain":2,"maybe":false,"status":0,"plainStatus":"Open"}""");

        foreach (var (name, value) in body.AsObject())
        {
            var schema = properties[name].ShouldNotBeNull(name);
            PatchSchemaTests.Validator(document, schema, version)(value!.ToJsonString()).ShouldBeTrue($"'{name}' should accept {value.ToJsonString()}: {schema.ToJsonString()}");
        }

        // The neighbours are described as before: a count is no boolean, and a status is one of its names.
        PatchSchemaTests.Validator(document, properties["plain"]!, version)("true").ShouldBeFalse(properties["plain"]!.ToJsonString());
        PatchSchemaTests.Validator(document, properties["plainStatus"]!, version)("0").ShouldBeFalse(properties["plainStatus"]!.ToJsonString());

        // And the converted ones say nothing of the wrapped type: no integer, none of the set's names.
        foreach (var name in (string[])["available", "maybe", "status"])
        {
            var said = document.Expand(properties[name])!.ToJsonString();
            said.ShouldNotContain("integer", customMessage: name);
            said.ShouldNotContain("\"Open\"", customMessage: name);
        }
    }
}
