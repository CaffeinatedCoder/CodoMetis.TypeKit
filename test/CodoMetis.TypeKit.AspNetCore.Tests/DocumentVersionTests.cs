using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.OpenApi;

namespace CodoMetis.TypeKit.AspNetCore.Tests;

/// <summary>
/// The version axis of these tests is the one ASP.NET writes (<see cref="OpenApiVersions"/>): a host that names no
/// version gets the target's default, 3.2 on ASP.NET Core 11 and 3.1 on 10, and each version the tests ask for is the
/// one the document states. Without this, a test "under 3.2" could read a 3.1 document and hold nothing about 3.2.
/// </summary>
public sealed class DocumentVersionTests
{
    private static string Stated(OpenApiSpecVersion version) => version switch
    {
        OpenApiSpecVersion.OpenApi2_0 => "2.0",
        OpenApiSpecVersion.OpenApi3_0 => "3.0.",
        OpenApiSpecVersion.OpenApi3_1 => "3.1.",
        _ => "3.2.",
    };

    public static TheoryData<OpenApiSpecVersion> Every => [.. OpenApiVersions.Every];

    [Theory]
    [MemberData(nameof(Every))]
    public async Task The_probe_host_s_document_states_the_version_it_was_asked_for(OpenApiSpecVersion version)
    {
        var document = await ProbeHost.DefaultDocumentAsync(version);

        ((string?)(document.Root["openapi"] ?? document.Root["swagger"])).ShouldNotBeNull().ShouldStartWith(Stated(version));
    }

    [Fact]
    public async Task A_host_that_names_no_version_writes_the_target_s_default()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = Environments.Production });
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Services.AddOpenApi(options => options.AddTypeKit());

        await using var app = builder.Build();
        app.MapOpenApi();
        await app.StartAsync(TestContext.Current.CancellationToken);

        var document = JsonNode.Parse(await app.GetTestClient().GetStringAsync("/openapi/v1.json", TestContext.Current.CancellationToken))!;

        ((string?)document["openapi"]).ShouldNotBeNull().ShouldStartWith(Stated(OpenApiVersions.Default));
#if NET11_0_OR_GREATER
        OpenApiVersions.Default.ShouldBe(OpenApiSpecVersion.OpenApi3_2);
#else
        OpenApiVersions.Default.ShouldBe(OpenApiSpecVersion.OpenApi3_1);
#endif
    }

    [Fact]
    public void The_axis_holds_3_2_on_net11_0_alone()
    {
#if NET11_0_OR_GREATER
        OpenApiVersions.Every.Select(Stated).ShouldBe(["3.2.", "3.1.", "3.0.", "2.0"]);
#else
        OpenApiVersions.Every.Select(Stated).ShouldBe(["3.1.", "3.0.", "2.0"]);
#endif
    }
}
