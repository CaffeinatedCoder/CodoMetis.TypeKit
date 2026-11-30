using System.Net;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http.Json;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace CodoMetis.TypeKit.Facts;

/// <summary>
/// design/knowledge/KB-062: a minimal API answers a JSON body it could not read with an empty 400 on ASP.NET Core 10
/// whatever the host adds. On ASP.NET Core 11, with <c>AddProblemDetails()</c>, the 400 is a validation problem that
/// carries the <see cref="JsonException"/>'s message under the property's path.
/// </summary>
public sealed class KB062
{
    public sealed record Holder(DayOfWeek Day);

    private static async Task<(HttpStatusCode Status, string Body)> PostAsync(bool problemDetails, bool validation)
    {
        var cancellation = TestContext.Current.CancellationToken;
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = Environments.Production });
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Services.Configure<JsonOptions>(options => options.SerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter()));
        if (problemDetails) builder.Services.AddProblemDetails();
        if (validation) builder.Services.AddValidation();

        await using var app = builder.Build();
        app.MapPost("/kb062", (Holder holder) => holder);
        await app.StartAsync(cancellation);

        using var response = await app.GetTestClient().PostAsync("/kb062", new StringContent("""{"day":"Noday"}""", Encoding.UTF8, "application/json"), cancellation);
        return (response.StatusCode, await response.Content.ReadAsStringAsync(cancellation));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    public async Task Without_problem_details_the_400_is_empty(bool problemDetails, bool validation)
    {
        var (status, body) = await PostAsync(problemDetails, validation);

        status.ShouldBe(HttpStatusCode.BadRequest);
        body.ShouldBeEmpty();
    }

    [Fact]
    public async Task With_problem_details_the_400_is_empty_on_10_and_a_validation_problem_with_the_converter_s_message_on_11()
    {
        var (status, body) = await PostAsync(problemDetails: true, validation: false);

        status.ShouldBe(HttpStatusCode.BadRequest);
#if NET11_0_OR_GREATER
        var problem = JsonNode.Parse(body)!;
        ((string?)problem["title"]).ShouldBe("One or more validation errors occurred.");
        ((string?)problem["errors"]!["$.day"]![0]).ShouldStartWith("The JSON value could not be converted to System.DayOfWeek. Path: $.day");
#else
        body.ShouldBeEmpty();
#endif
    }
}
