using CodoMetis.TypeKit.Generators.Probes;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.OpenApi;

namespace CodoMetis.TypeKit.AspNetCore.Tests;

/// <summary>
/// A value object bound from the route, the query string or a header publishes exactly the schema a
/// parameter of the wrapped type publishes.
/// </summary>
/// <remarks>
/// ASP.NET hands the transformer such a parameter as <see cref="string"/>, since it binds through the
/// generated <c>TryParse</c>. Minimal APIs name the value object in the parameter's type, MVC in its
/// model metadata, and for an MVC <c>[FromQuery]</c> object the parameter's descriptor names the
/// container, so each shape has a case of its own.
/// </remarks>
public sealed class ParameterTests
{
    public static TheoryData<string, string, string, string, OpenApiSpecVersion> Parameters()
    {
        var data = new TheoryData<string, string, string, string, OpenApiSpecVersion>();
        foreach (var version in OpenApiVersions.V3)
        foreach (var (probe, control, name) in new[]
                 {
                     ("/probes/{id}", "/controls/{id}", "id"),                     // minimal API, route
                     ("/probes", "/controls", "since"),                            // minimal API, query
                     ("/probes", "/controls", "limit"),                            // minimal API, optional query
                     ("/probes", "/controls", "code"),                             // minimal API, optional query, validated, wraps a string
                     ("/probes/search", "/controls/search", "Customer"),           // [AsParameters]
                     ("/probes/search", "/controls/search", "Limit"),              // [AsParameters], optional
                     ("/probes/header", "/controls/header", "X-Probe"),            // header
                     ("/probes/spans", "/controls/spans", "span"),                 // minimal API, query, a wrapped type ASP.NET does not describe
                     // ASP.NET's list of types a parameter is described as (EndpointModelMetadata.GetDisplayType),
                     // beside Guid, int and DateTimeOffset above: one control each.
                     ("/probes/kinds", "/controls/kinds", "flag"),
                     ("/probes/kinds", "/controls/kinds", "ratio"),
                     ("/probes/kinds", "/controls/kinds", "weekday"),
                     ("/probes/kinds", "/controls/kinds", "timestamp"),
                     ("/probes/kinds", "/controls/kinds", "date"),
                     ("/probes/kinds", "/controls/kinds", "time"),
                     ("/probes/kinds", "/controls/kinds", "duration"),
                     ("/probes/kinds", "/controls/kinds", "amount"),
                     ("/probes/kinds", "/controls/kinds", "uri"),
                     ("/mvc/probes/{id}", "/mvc/controls/{id}", "id"),             // MVC, route
                     ("/mvc/probes/{id}", "/mvc/controls/{id}", "limit"),          // MVC, optional query
                     ("/mvc/probes/search", "/mvc/controls/search", "Customer"),   // MVC, [FromQuery] object, optional
                     ("/mvc/probes/search", "/mvc/controls/search", "Limit"),      // MVC, [FromQuery] object
                     ("/mvc/probes/spans", "/mvc/controls/spans", "span"),         // MVC, query, a wrapped type ASP.NET does not describe
                 })
            data.Add(probe, control, "get", name, version);

        return data;
    }

    [Theory]
    [MemberData(nameof(Parameters))]
    public async Task A_value_object_parameter_publishes_the_schema_of_a_wrapped_type_parameter(
        string probePath, string controlPath, string method, string name, OpenApiSpecVersion version)
    {
        var document = await ProbeHost.DefaultDocumentAsync(version);

        var valueObject = document.Parameter(probePath, method, name);
        var control = document.Parameter(controlPath, method, name);

        document.Resolve(valueObject).ShouldDescribeTheSameAs(document.Resolve(control), $"{method} {probePath} {name}");
    }

    [Theory]
    [InlineData("/probes")]
    [InlineData("/mvc/probes/by-ids")]
    public async Task A_query_array_of_value_objects_has_their_component_as_its_items(string path)
    {
        var document = await ProbeHost.DefaultDocumentAsync();

        var items = document.Parameter(path, "get", "ids")["items"].ShouldNotBeNull("the array lost its items");

        document.Resolve(items).ShouldDescribeTheSameAs(document.Component("ProbeId"), path);
    }

    /// <summary>
    /// MVC names no type for a complex type bound from the route under a name of its own, and the
    /// closed-set transformer threw on it: the whole document failed. Neither a value object nor a set,
    /// the parameter is what ASP.NET writes without <c>AddTypeKit()</c>; a set and a value object bound
    /// the same way are still described.
    /// </summary>
    [Theory]
#if NET11_0_OR_GREATER
    [InlineData(OpenApiSpecVersion.OpenApi3_2)]
#endif
    [InlineData(OpenApiSpecVersion.OpenApi3_1)]
    [InlineData(OpenApiSpecVersion.OpenApi3_0)]
    [InlineData(OpenApiSpecVersion.OpenApi2_0)]
    public async Task A_parameter_MVC_names_no_type_for_is_described_as_ASP_NET_describes_it(OpenApiSpecVersion version)
    {
        var withTypeKit = await ProbeHost.DocumentAsync(openApi => openApi.AddTypeKit(), version: version, controllers: [typeof(RenamedRouteController)]);
        var without = await ProbeHost.DocumentAsync(version: version, controllers: [typeof(RenamedRouteController)]);

        Parameters(withTypeKit, "/mvc/renamed/{key}").ShouldDescribeTheSameAs(Parameters(without, "/mvc/renamed/{key}"), version.ToString());
        Parameters(withTypeKit, "/mvc/renamed/id/{key}").ShouldDescribeTheSameAs(Parameters(withTypeKit, "/mvc/renamed/guid/{key}"), version.ToString());

        // 2.0 writes a parameter's keywords on the parameter, 3.x in its schema.
        var set = Parameters(withTypeKit, "/mvc/renamed/status/{key}")[0]!;
        ((set["schema"] ?? set)["enum"]?.AsArray().Select(name => name!.GetValue<string>())).ShouldBe(["Open", "Shipped", "Cancelled"], set.ToJsonString());
    }

    private static JsonArray Parameters(OpenApiJson document, string path) =>
        document.Root["paths"]?[path]?["get"]?["parameters"]?.AsArray() ?? throw new InvalidOperationException($"No parameters for GET {path}.");

    public sealed record RenamedKey(int Value);

    [ApiController]
    public sealed class RenamedRouteController : ControllerBase
    {
        [HttpGet("/mvc/renamed/{key}")]
        public int Get([FromRoute(Name = "key")] RenamedKey key) => 0;

        [HttpGet("/mvc/renamed/status/{key}")]
        public int Status([FromRoute(Name = "key")] ProbeStatus key) => 0;

        [HttpGet("/mvc/renamed/id/{key}")]
        public int Id([FromRoute(Name = "key")] ProbeId key) => 0;

        [HttpGet("/mvc/renamed/guid/{key}")]
        public int Guid([FromRoute(Name = "key")] Guid key) => 0;
    }
}
