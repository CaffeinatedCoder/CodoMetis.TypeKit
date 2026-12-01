#if NET11_0_OR_GREATER
using System.Collections.Concurrent;
using System.Numerics;
using CodoMetis.TypeKit.ValueObjects;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.OpenApi;

namespace CodoMetis.TypeKit.AspNetCore.Tests;

public readonly partial record struct SchemaDecimal32 : IValue<Decimal32>;
public readonly partial record struct SchemaDecimal64 : IValue<Decimal64>;
public readonly partial record struct SchemaDecimal128 : IValue<Decimal128>;
public readonly partial record struct SchemaBFloat16 : IValue<BFloat16>;

/// <summary>The number types .NET 11 adds, each as a value object and beside it as itself, under the same names.</summary>
public sealed record NumberTypeProbe(SchemaDecimal32 Small, SchemaDecimal64 Medium, SchemaDecimal128 Large, SchemaBFloat16 Brain, SchemaDecimal128? MaybeLarge, Dictionary<string, SchemaBFloat16> ByName, List<SchemaDecimal64> Mediums);

/// <summary>The same names as <see cref="NumberTypeProbe"/>, with the wrapped types.</summary>
public sealed record NumberTypeControl(Decimal32 Small, Decimal64 Medium, Decimal128 Large, BFloat16 Brain, Decimal128? MaybeLarge, Dictionary<string, BFloat16> ByName, List<Decimal64> Mediums);

/// <summary>
/// A value object over <see cref="Decimal32"/>, <see cref="Decimal64"/>, <see cref="Decimal128"/> or
/// <see cref="BFloat16"/> publishes the schema ASP.NET Core 11 writes for the type it wraps (issue 212): in a JSON
/// position as a component and inlined, and as a query parameter, which ASP.NET describes as a string for each of
/// the four, as for any parsable type off its list.
/// </summary>
public sealed class NumberTypeSchemaTests
{
    private static readonly ConcurrentDictionary<(OpenApiSpecVersion, bool), Task<OpenApiJson>> Documents = new();

    private static readonly string[] Properties = ["small", "medium", "large", "brain", "maybeLarge", "byName", "mediums"];

    public static TheoryData<string, OpenApiSpecVersion, bool> Cells()
    {
        var data = new TheoryData<string, OpenApiSpecVersion, bool>();
        foreach (var version in OpenApiVersions.Every)
        foreach (var inline in new[] { false, true })
        foreach (var property in Properties)
            data.Add(property, version, inline);

        return data;
    }

    [Theory]
    [MemberData(nameof(Cells))]
    public async Task A_value_object_over_a_net11_number_type_publishes_its_wrapped_types_schema(string property, OpenApiSpecVersion version, bool inline)
    {
        var document = await Document(version, inline);

        var valueObject = document.Property(nameof(NumberTypeProbe), property);
        var control     = document.Property(nameof(NumberTypeControl), property);

        if (inline)
        {
            valueObject.ToJsonString().ShouldNotContain("Schema", customMessage: $"'{property}' refers to a value object's component: {valueObject.ToJsonString()}");
            document.Expand(valueObject)!.ShouldDescribeTheSameAs(document.Expand(control)!, property);
        }
        else
        {
            document.Expand(document.Resolve(valueObject))!.ShouldDescribeTheSameAs(document.Expand(document.Resolve(control))!, property);
        }
    }

    public static TheoryData<string, OpenApiSpecVersion> Parameters()
    {
        var data = new TheoryData<string, OpenApiSpecVersion>();
        foreach (var version in OpenApiVersions.V3)
        foreach (var name in new[] { "small", "medium", "large", "brain" })
            data.Add(name, version);

        return data;
    }

    [Theory]
    [MemberData(nameof(Parameters))]
    public async Task A_value_object_parameter_over_a_net11_number_type_publishes_its_wrapped_types_parameter_schema(string name, OpenApiSpecVersion version)
    {
        var document = await Document(version, inline: false);

        document.Resolve(document.Parameter("/net11/numbers/probe", "get", name))
                .ShouldDescribeTheSameAs(document.Resolve(document.Parameter("/net11/numbers/control", "get", name)), name);
    }

    /// <summary>What ASP.NET Core 11 writes for the wrapped types, so the parity above is not two empty schemas agreeing.</summary>
    [Fact]
    public async Task The_wrapped_types_have_a_schema_of_their_own()
    {
        var document = await Document(OpenApiVersions.Default, inline: true);

        foreach (var property in new[] { "small", "medium", "large", "brain" })
            document.Expand(document.Property(nameof(NumberTypeControl), property))!.ToJsonString().ShouldContain("number", customMessage: property);
    }

    private static Task<OpenApiJson> Document(OpenApiSpecVersion version, bool inline) =>
        Documents.GetOrAdd((version, inline), static key => ProbeHost.DocumentAsync(
            openApi => openApi.AddTypeKit(typeKit => typeKit.InlineValueObjects = key.Item2),
            version: key.Item1,
            endpoints: app =>
            {
                app.MapPost("/net11/numbers/probe", NumberTypeProbe (NumberTypeProbe body) => body);
                app.MapPost("/net11/numbers/control", NumberTypeControl (NumberTypeControl body) => body);
                app.MapGet("/net11/numbers/probe", int (SchemaDecimal32 small, SchemaDecimal64 medium, SchemaDecimal128 large, SchemaBFloat16 brain) => 0);
                app.MapGet("/net11/numbers/control", int (Decimal32 small, Decimal64 medium, Decimal128 large, BFloat16 brain) => 0);
            }));
}
#endif
