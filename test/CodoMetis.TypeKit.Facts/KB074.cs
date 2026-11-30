using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.OpenApi;

namespace CodoMetis.TypeKit.Facts;

/// <summary>
/// design/knowledge/KB-074: a host that names no <c>OpenApiVersion</c> writes an OpenAPI 3.1 document on ASP.NET Core
/// 10 and a 3.2 document on ASP.NET Core 11, whose schemas are the ones it writes under 3.1.
/// </summary>
public sealed class KB074
{
    public sealed record Holder(int? Maybe, DayOfWeek Day, List<Guid> Ids, Dictionary<string, decimal> Prices);

    private static async Task<JsonNode> DocumentAsync(OpenApiSpecVersion? version)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = Environments.Production });
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Services.AddOpenApi(options =>
        {
            if (version is { } named) options.OpenApiVersion = named;
        });

        await using var app = builder.Build();
        app.MapPost("/kb072", ([FromBody] Holder holder, [FromQuery] int? limit) => holder);
        app.MapOpenApi();
        await app.StartAsync(TestContext.Current.CancellationToken);

        return JsonNode.Parse(await app.GetTestClient().GetStringAsync("/openapi/v1.json", TestContext.Current.CancellationToken))!;
    }

    [Fact]
    public async Task A_host_that_names_no_version_writes_3_1_on_10_and_3_2_on_11()
    {
        var stated = (string?)(await DocumentAsync(null))["openapi"];

#if NET11_0_OR_GREATER
        stated.ShouldBe("3.2.0");
#else
        stated.ShouldNotBeNull().ShouldStartWith("3.1.");
#endif
    }

#if NET11_0_OR_GREATER
    [Fact]
    public async Task On_11_a_3_2_document_s_paths_and_components_are_3_1_s()
    {
        var latest = await DocumentAsync(OpenApiSpecVersion.OpenApi3_2);
        var before = await DocumentAsync(OpenApiSpecVersion.OpenApi3_1);

        latest["paths"]!.ToJsonString().ShouldBe(before["paths"]!.ToJsonString());
        latest["components"]!.ToJsonString().ShouldBe(before["components"]!.ToJsonString());
    }
#endif
}
