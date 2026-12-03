using System.Net;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using CodoMetis.TypeKit;
using CodoMetis.TypeKit.ValueObjects;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace ReadmeSamples.Web.RefusedValues;

public enum PageFault { NotPositive, TooLarge }

public readonly partial record struct PageSize : IValidatedValue<PageSize, int, PageFault>
{
    public static Result<PageSize, PageFault> Create(int value) =>
        value <= 0 ? Result.Error(PageFault.NotPositive) : value > 100 ? Result.Error(PageFault.TooLarge) : new PageSize(value);
}

public interface IOrderList
{
    int[] List(PageSize page);
}

public static class RefusedValueHost
{
    public static void Use(WebApplicationBuilder builder)
    {
        // sample: CodoMetis.TypeKit.AspNetCore/refused-value
        builder.Services.AddProblemDetails();

        // end sample
    }

    public static void Map(WebApplication app, IOrderList orders)
    {
#pragma warning disable ASP0020 // the value object is declared in this project
        // sample: CodoMetis.TypeKit.AspNetCore/refused-value
        var api = app.MapGroup("").WithValueObjectFaults();                 // or on one endpoint

        api.MapGet("/orders", (PageSize page) => orders.List(page));        // a query parameter, through the generated TryParse
        // end sample
#pragma warning restore ASP0020
    }

    public static void InDevelopment(WebApplicationBuilder builder)
    {
        // sample: CodoMetis.TypeKit.AspNetCore/refused-value-development
        builder.Services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = false);
        // end sample
    }
}

public sealed partial class RefusedValueSampleTests
{
    private const string Readme = "src/CodoMetis.TypeKit.AspNetCore/README.md";

    private sealed class Orders : IOrderList
    {
        public int[] List(PageSize page) => [page.Value];
    }

    private static async Task<WebApplication> HostAsync(string environment, bool development = false)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = environment });
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        RefusedValueHost.Use(builder);
        if (development) RefusedValueHost.InDevelopment(builder);

        var app = builder.Build();
        RefusedValueHost.Map(app, new Orders());
        await app.StartAsync(TestContext.Current.CancellationToken);

        return app;
    }

    /// <summary>The problem the README shows under "Why a route or query value was refused", against what the sample's host answers.</summary>
    [Fact]
    public async Task A_refused_page_is_answered_with_the_problem_the_README_shows()
    {
        await using var app = await HostAsync(Environments.Production);

        using var response = await app.GetTestClient().GetAsync("/orders?page=500", TestContext.Current.CancellationToken);
        var answered = JsonNode.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken))!.AsObject();

        var section = SampleOutputs.Readme(Readme).Split("## Why a route or query value was refused")[1];
        var shown = JsonNode.Parse(JsonBlock().Match(section).Groups["body"].Value)!.AsObject();

        ((int)response.StatusCode).ShouldBe(shown["status"]!.GetValue<int>());
        answered.Select(member => member.Key).Order().ShouldBe(shown.Select(member => member.Key).Order());
        foreach (var (name, value) in shown.Where(member => member.Key != "traceId"))
            JsonNode.DeepEquals(answered[name], value).ShouldBeTrue($"{name}: {answered[name]?.ToJsonString()} where the README shows {value?.ToJsonString()}");

        (await app.GetTestClient().GetStringAsync("/orders?page=50", TestContext.Current.CancellationToken)).ShouldBe("[50]");
    }

    /// <summary>The README's line for <c>Development</c>: with it the host answers there as in production.</summary>
    [Fact]
    public async Task In_Development_the_README_s_line_gives_the_same_answer()
    {
        await using var app = await HostAsync(Environments.Development, development: true);

        using var response = await app.GetTestClient().GetAsync("/orders?page=500", TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        JsonNode.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken))!["errors"]!.ToJsonString().ShouldBe("""{"page":["TooLarge"]}""");
    }

    [GeneratedRegex(@"^```json\n(?<body>.*?)\n```", RegexOptions.Multiline | RegexOptions.Singleline)]
    private static partial Regex JsonBlock();
}
