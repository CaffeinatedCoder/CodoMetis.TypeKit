using CodoMetis.TypeKit.Generators.Probes;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.OpenApi;

namespace CodoMetis.TypeKit.AspNetCore.Tests;

/// <summary>
/// A value-object property marked <c>[Obsolete]</c> is deprecated in the document where the same property over the
/// wrapped type is, and the value object's schema stays the wrapped type's (issue 317).
/// </summary>
/// <remarks>
/// ASP.NET Core 11 writes <c>[Obsolete]</c> as <c>deprecated: true</c> on the property's schema; ASP.NET Core 10 writes
/// nothing, and OpenAPI 2.0 has no such keyword. Where the value object is a component, the keyword sits beside the
/// <c>$ref</c>, which OpenAPI 3.1 and 3.2 allow. OpenAPI 3.0 does not, and Microsoft.OpenApi writes a 3.0 reference
/// alone, so there the property loses it, as any property whose schema is a component does (the record beside it is
/// the control); the AspNetCore README says so.
/// </remarks>
public sealed class DeprecatedPropertyTests
{
    public sealed record DeprecatedLine(int Quantity);

#pragma warning disable CS0618 // The properties are obsolete on purpose.
    public sealed record DeprecatedHolder([property: Obsolete("Use Current.")] ProbeId Old, [property: Obsolete("Use Current.")] Guid OldGuid, ProbeId Current,
                                          [property: Obsolete("Use Current.")] DeprecatedLine OldLine, DeprecatedLine Line);
#pragma warning restore CS0618

    public static TheoryData<OpenApiSpecVersion, bool> Rows => new(OpenApiVersions.Every.SelectMany(version => new[] { (version, false), (version, true) }));

    private static Task<OpenApiJson> DocumentAsync(OpenApiSpecVersion version, bool inline) => ProbeHost.DocumentAsync(
        openApi => openApi.AddTypeKit(typeKit => typeKit.InlineValueObjects = inline),
        version: version,
        endpoints: app => app.MapPost("/deprecated", (DeprecatedHolder holder) => holder));

    [Theory]
    [MemberData(nameof(Rows))]
    public async Task An_obsolete_value_object_property_is_deprecated_as_the_wrapped_type_s_is(OpenApiSpecVersion version, bool inline)
    {
        var document = await DocumentAsync(version, inline);
        var holder = document.Component(nameof(DeprecatedHolder));
        var old = holder["properties"]!["old"]!;
        var oldGuid = holder["properties"]!["oldGuid"]!;

        var deprecated = Deprecated(oldGuid);
#if NET11_0_OR_GREATER
        deprecated.ShouldBe(version != OpenApiSpecVersion.OpenApi2_0, "ASP.NET Core 11 writes [Obsolete] as deprecated from OpenAPI 3.0 on");
        // OpenAPI 3.0 writes a reference alone: the value object's component loses it, as the record's does.
        var lost = version == OpenApiSpecVersion.OpenApi3_0 && !inline;
#else
        deprecated.ShouldBeFalse("ASP.NET Core 10 writes no deprecated");
        var lost = false;
#endif
        Deprecated(old).ShouldBe(deprecated && !lost, old.ToJsonString());
        Deprecated(holder["properties"]!["oldLine"]!).ShouldBe(deprecated && version != OpenApiSpecVersion.OpenApi3_0, "the control, a record that is a component");
        Deprecated(holder["properties"]!["current"]!).ShouldBeFalse();

        Described(document, old).ShouldDescribeTheSameAs(Described(document, oldGuid), "the property's schema, deprecated aside");
        if (!inline) document.Component(nameof(ProbeId)).ShouldDescribeTheSameAs(Described(document, holder["properties"]!["current"]!), "the component, which is not deprecated");
    }

    private static bool Deprecated(JsonNode schema) => schema["deprecated"]?.GetValue<bool>() == true;

    /// <summary>The schema with its references followed and <c>deprecated</c> left out.</summary>
    private static JsonNode Described(OpenApiJson document, JsonNode schema)
    {
        var copy = schema.DeepClone().AsObject();
        copy.Remove("deprecated");
        return document.Expand(copy)!;
    }
}
