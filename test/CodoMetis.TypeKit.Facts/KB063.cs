using System.Text.Json.Serialization.Metadata;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http.Json;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CodoMetis.TypeKit.Facts;

/// <summary>
/// design/knowledge/KB-063: in a host with <c>AddOpenApi()</c>, whose JSON context ASP.NET puts first in the resolver
/// chain, a <see cref="decimal"/> is written by a resolver the application inserted first on ASP.NET Core 10 and by the
/// options' converter on ASP.NET Core 11. Without ASP.NET the resolver's converter writes on both (KB-007).
/// </summary>
public sealed class KB063
{
    private static async Task<JsonSerializerOptions> HostOptionsAsync()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = Environments.Production });
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Services.ConfigureHttpJsonOptions(options =>
        {
            options.SerializerOptions.Converters.Add(new DecimalStringConverter());
            options.SerializerOptions.TypeInfoResolverChain.Insert(0, new ResolverOf<decimal>(new DecimalNumberConverter()));
        });
        builder.Services.AddOpenApi();

        await using var app = builder.Build();
        await app.StartAsync(TestContext.Current.CancellationToken);
        return app.Services.GetRequiredService<IOptions<JsonOptions>>().Value.SerializerOptions;
    }

    [Fact]
    public async Task ASP_NET_s_OpenAPI_context_comes_first_in_the_chain_before_the_application_s_resolver()
    {
        var options = await HostOptionsAsync();

        options.TypeInfoResolverChain.Select(resolver => resolver.GetType().Name)
               .ShouldBe(["OpenApiJsonSchemaContext", "ResolverOf`1", nameof(DefaultJsonTypeInfoResolver)]);
    }

    [Fact]
    public async Task A_decimal_is_written_by_the_resolver_on_10_and_by_the_options_converter_on_11()
    {
        var options = await HostOptionsAsync();

#if NET11_0_OR_GREATER
        options.GetTypeInfo(typeof(decimal)).Converter.ShouldBeOfType<DecimalStringConverter>();
        JsonSerializer.Serialize(7.8m, options).ShouldBe("\"7.8\"");
#else
        options.GetTypeInfo(typeof(decimal)).Converter.ShouldBeOfType<DecimalNumberConverter>();
        JsonSerializer.Serialize(7.8m, options).ShouldBe("7.8");
#endif
    }
}
