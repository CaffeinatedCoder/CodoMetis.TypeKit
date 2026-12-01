using System.ComponentModel.DataAnnotations;
using System.Text;
using CodoMetis.TypeKit.Generators.Probes;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace CodoMetis.TypeKit.AspNetCore.Validation.Tests;

public sealed record Line([property: Required] string? Sku, ProbeCount Count, ProbeCode Code, ProbeLabel? Label);

/// <summary>Plain value objects (<see cref="ProbeId"/>, <see cref="ProbeCount"/>), validated ones (<see cref="ProbeCode"/>), a record class, nested and in lists.</summary>
public sealed record Order(ProbeId Id, ProbeCode Code, [property: Required] ProbeLabel? Label, ProbeCount Count, List<Line> Lines, ProbeId[] Related);

public sealed record Ranged([property: Range(1, 10)] ProbeCount Count);

public sealed record LengthLimited([property: StringLength(3)] ProbeName Name);

public sealed record MaxLengthLimited([property: MaxLength(3)] ProbeLabel? Label);

/// <summary>
/// ASP.NET Core's built-in validation, <c>AddValidation()</c>, over minimal-API bodies of value objects (issue 317), on
/// ASP.NET Core 10 and 11.
/// </summary>
/// <remarks>
/// The validator walks the body's own types, lists included, and never into a value object: a value object has no
/// attribute of its own for it to check. A data-annotation attribute on a value-object property is checked against
/// the value object, not what it wraps: <c>[Range]</c> converts it through its generated type converter and works,
/// <c>[StringLength]</c> and <c>[MaxLength]</c> need a string or a collection and fail on every request: ASP.NET Core 10
/// reports the attribute's exception as the property's error, a 400, and ASP.NET Core 11 lets it through, a 500.
/// </remarks>
public sealed class ValidationTests
{
    private const string Valid = """{"id":"0199a3f4-1c00-7000-8000-000000000001","code":"ABC","label":"x","count":3,"lines":[{"sku":"a","count":1,"code":"DEF","label":null},{"sku":"b","count":2,"code":"GHI","label":"y"}],"related":["0199a3f4-1c00-7000-8000-000000000001"]}""";

    private static async Task<WebApplication> StartAsync()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = Environments.Production });
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Services.AddProblemDetails();
        builder.Services.AddValidation();
        var app = builder.Build();
        app.MapPost("/order", (Order order) => order);
        app.MapPost("/ranged", (Ranged body) => body);
        app.MapPost("/length", (LengthLimited body) => body);
        app.MapPost("/max-length", (MaxLengthLimited body) => body);
        await app.StartAsync(TestContext.Current.CancellationToken);
        return app;
    }

    private static async Task<(HttpStatusCode Status, string Body)> PostAsync(WebApplication app, string path, string body)
    {
        var cancellation = TestContext.Current.CancellationToken;
        using var response = await app.GetTestClient().PostAsync(path, new StringContent(body, Encoding.UTF8, "application/json"), cancellation);
        return (response.StatusCode, await response.Content.ReadAsStringAsync(cancellation));
    }

    private static JsonObject Errors(string body) => JsonNode.Parse(body)!["errors"]!.AsObject();

    [Fact]
    public async Task A_valid_body_of_value_objects_reaches_the_endpoint_unchanged()
    {
        await using var app = await StartAsync();

        var (status, body) = await PostAsync(app, "/order", Valid);

        status.ShouldBe(HttpStatusCode.OK);
        JsonNode.DeepEquals(JsonNode.Parse(body), JsonNode.Parse(Valid)).ShouldBeTrue(body);
    }

    [Fact]
    public async Task The_validator_reports_the_body_s_own_attributes_by_path_and_nothing_of_a_value_object()
    {
        await using var app = await StartAsync();
        var invalid = Valid.Replace("\"label\":\"x\"", "\"label\":null", StringComparison.Ordinal).Replace("\"sku\":\"b\"", "\"sku\":null", StringComparison.Ordinal);

        var (status, body) = await PostAsync(app, "/order", invalid);

        status.ShouldBe(HttpStatusCode.BadRequest);
        Errors(body).Select(error => error.Key).ShouldBe(["Label", "Lines[1].Sku"], ignoreOrder: true);
        ((string?)Errors(body)["Label"]![0]).ShouldBe("The Label field is required.");
    }

    [Fact]
    public async Task Range_on_a_value_object_over_a_number_is_checked_against_the_number()
    {
        await using var app = await StartAsync();

        (await PostAsync(app, "/ranged", """{"count":3}""")).Status.ShouldBe(HttpStatusCode.OK);
        var (status, body) = await PostAsync(app, "/ranged", """{"count":30}""");

        status.ShouldBe(HttpStatusCode.BadRequest);
        ((string?)Errors(body)["Count"]![0]).ShouldBe("The field Count must be between 1 and 10.");
    }

    [Fact]
    public async Task StringLength_on_a_value_object_fails_every_request()
    {
        await using var app = await StartAsync();

#if NET11_0_OR_GREATER
        (await Should.ThrowAsync<InvalidCastException>(() => PostAsync(app, "/length", """{"name":"abc"}"""))).Message
            .ShouldBe("Unable to cast object of type 'CodoMetis.TypeKit.Generators.Probes.ProbeName' to type 'System.String'.");
#else
        var (status, body) = await PostAsync(app, "/length", """{"name":"abc"}""");
        status.ShouldBe(HttpStatusCode.BadRequest);
        ((string?)Errors(body)["Name"]![0]).ShouldBe("Unable to cast object of type 'CodoMetis.TypeKit.Generators.Probes.ProbeName' to type 'System.String'.");
#endif
    }

    [Fact]
    public async Task MaxLength_on_a_value_object_fails_every_request()
    {
        await using var app = await StartAsync();
        const string Message = "The field of type CodoMetis.TypeKit.Generators.Probes.ProbeLabel must be a string, array or ICollection type.";

#if NET11_0_OR_GREATER
        (await Should.ThrowAsync<InvalidCastException>(() => PostAsync(app, "/max-length", """{"label":"abc"}"""))).Message.ShouldBe(Message);
#else
        var (status, body) = await PostAsync(app, "/max-length", """{"label":"abc"}""");
        status.ShouldBe(HttpStatusCode.BadRequest);
        ((string?)Errors(body)["Label"]![0]).ShouldBe(Message);
#endif
    }
}
