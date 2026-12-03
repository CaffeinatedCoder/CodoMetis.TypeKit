using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace CodoMetis.TypeKit.Facts;

/// <summary>
/// design/knowledge/KB-092: a minimal API runs its endpoint filters when a route, query or header value failed to
/// bind, with the status already 400 and the failed argument at its default, and what the filter returns is the
/// response; a JSON body it could not read returns before the filters; and while <c>ThrowOnBadRequest</c> is on the
/// framework throws before either.
/// </summary>
public sealed class KB092
{
    public sealed record Holder(DayOfWeek Day);

    private sealed record Seen(int Status, string Arguments);

    private static async Task<(HttpStatusCode Status, string Body, List<Seen> Seen, bool Ran)> SendAsync(
        HttpRequestMessage request, bool throwOnBadRequest = false, bool answer = false)
    {
        var seen = new List<Seen>();
        var ran = false;

        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = Environments.Production });
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = throwOnBadRequest);

        await using var app = builder.Build();
        var group = app.MapGroup("").AddEndpointFilter(async (context, next) =>
        {
            seen.Add(new(context.HttpContext.Response.StatusCode, string.Join(",", context.Arguments.Select(argument => argument?.ToString() ?? "null"))));

            return answer && context.HttpContext.Response.StatusCode == 400 ? Results.Text("the filter's", statusCode: 400) : await next(context);
        });
        group.MapGet("/route/{number}", (int number) => { ran = true; return number; });
        group.MapGet("/query", (int number, Guid id) => { ran = true; return number; });
        group.MapGet("/header", ([FromHeader(Name = "X-Number")] int number) => { ran = true; return number; });
        group.MapPost("/body", (Holder holder) => { ran = true; return holder.Day.ToString(); });
        await app.StartAsync(TestContext.Current.CancellationToken);

        using var response = await app.GetTestClient().SendAsync(request, TestContext.Current.CancellationToken);

        return (response.StatusCode, await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken), seen, ran);
    }

    private static HttpRequestMessage Get(string path, string? header = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, path);
        if (header is not null) request.Headers.Add("X-Number", header);
        return request;
    }

    private static HttpRequestMessage Post(string json) =>
        new(HttpMethod.Post, "/body") { Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json") };

    [Fact]
    public async Task A_value_that_binds_reaches_the_filter_with_200_and_the_handler_runs()
    {
        var (status, body, seen, ran) = await SendAsync(Get("/route/5"));

        (status, body, ran).ShouldBe((HttpStatusCode.OK, "5", true));
        seen.ShouldBe([new(200, "5")]);
    }

    [Theory]
    [InlineData("/route/abc", null, "0")]
    [InlineData("/query?number=abc&id=also", null, "0,00000000-0000-0000-0000-000000000000")]
    [InlineData("/query", null, "0,00000000-0000-0000-0000-000000000000")]
    [InlineData("/header", "abc", "0")]
    public async Task A_value_that_failed_to_bind_reaches_the_filter_with_400_and_its_default(string path, string? header, string arguments)
    {
        var (status, body, seen, ran) = await SendAsync(Get(path, header));

        (status, body, ran).ShouldBe((HttpStatusCode.BadRequest, "", false));
        seen.ShouldBe([new(400, arguments)]);
    }

    [Fact]
    public async Task What_the_filter_returns_is_the_response()
    {
        var (status, body, _, ran) = await SendAsync(Get("/route/abc"), answer: true);

        (status, body, ran).ShouldBe((HttpStatusCode.BadRequest, "the filter's", false));
    }

    [Theory]
    [InlineData("""{"day":"Noday"}""")]
    [InlineData("""{"day":""")]
    public async Task A_JSON_body_that_could_not_be_read_returns_before_the_filters(string json)
    {
        var (status, _, seen, ran) = await SendAsync(Post(json));

        (status, ran).ShouldBe((HttpStatusCode.BadRequest, false));
        seen.ShouldBeEmpty();
    }

    [Fact]
    public async Task While_ThrowOnBadRequest_is_on_the_framework_throws_before_the_filters()
    {
        var thrown = await Should.ThrowAsync<BadHttpRequestException>(() => SendAsync(Get("/route/abc"), throwOnBadRequest: true));

        // The framework's message quotes the value.
        thrown.Message.ShouldBe("Failed to bind parameter \"int number\" from \"abc\".");
        thrown.StatusCode.ShouldBe(400);
    }

    /// <summary>What a filter factory is given to find the raw value again: each parameter's type, name and binding attribute.</summary>
    [Fact]
    public async Task A_filter_factory_is_given_the_handler_s_parameters()
    {
        var parameters = new List<string>();

        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = Environments.Production });
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();

        await using var app = builder.Build();
        app.MapGet("/header/{id}", (Guid id, int? page, [FromHeader(Name = "X-Number")] int[] numbers) => id)
           .AddEndpointFilterFactory((context, next) =>
           {
               parameters.AddRange(context.MethodInfo.GetParameters().Select(parameter =>
                   $"{parameter.ParameterType.Name} {parameter.Name} [{string.Join(",", parameter.GetCustomAttributes(inherit: false).OfType<Microsoft.AspNetCore.Http.Metadata.IFromHeaderMetadata>().Select(header => header.Name))}]"));
               return next;
           });
        await app.StartAsync(TestContext.Current.CancellationToken);
        await app.GetTestClient().GetAsync("/header/x", TestContext.Current.CancellationToken);

        parameters.ShouldBe(["Guid id []", "Nullable`1 page []", "Int32[] numbers [X-Number]"]);
    }
}
