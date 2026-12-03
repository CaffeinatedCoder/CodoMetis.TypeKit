using System.Net;
using System.Text.Json.Nodes;
using CodoMetis.TypeKit.CompilerServices;
using CodoMetis.TypeKit.Generators.Probes;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace CodoMetis.TypeKit.AspNetCore.Tests;

/// <summary>
/// <c>WithValueObjectFaults()</c>: a route, query or header value that a value object refused answers a validation
/// problem naming the parameter and the fault, where the endpoint answered an empty 400 (issue 260, decision 152).
/// </summary>
/// <remarks>
/// Every request is sent to two hosts, one with the filter and one without. The filter changes no status and no
/// answer of a request that bound, and what it says of a 400 is stated per row: where a value comes from (a route
/// value, a query value, a header, each by its own name or one an attribute gives) crossed with what the parameter
/// is (one value, an optional one, a list, a class, a value object that refuses nothing).
/// </remarks>
public sealed class RefusedValueTests
{
    private const string Secret = "SECRET-7f3a";

    private sealed record CodeHolder(ProbeCode Code);

    private static void Map(IEndpointRouteBuilder app)
    {
        app.MapGet("/route/{percentage}", (ProbePercentage percentage) => percentage.Value);
        app.MapGet("/query", (ProbePercentage percentage) => percentage.Value);
        app.MapGet("/optional", (ProbePercentage? percentage) => percentage?.Value ?? -1);
        app.MapGet("/named", ([FromQuery(Name = "p")] ProbePercentage percentage) => percentage.Value);
        app.MapGet("/routed/{value}", ([FromRoute(Name = "value")] ProbeCode code) => code.Value);
        app.MapGet("/header", ([FromHeader(Name = "X-Percentage")] ProbePercentage percentage) => percentage.Value);
        app.MapGet("/list", (ProbePercentage[] percentages) => percentages.Sum(percentage => percentage.Value));
        app.MapGet("/header-list", ([FromHeader(Name = "X-Percentages")] ProbePercentage[] percentages) => percentages.Sum(percentage => percentage.Value));
        app.MapGet("/several/{id}", (ProbeId id, ProbePercentage percentage, ProbeCode code) => $"{id.Value}/{percentage.Value}/{code.Value}");
        app.MapGet("/plain", (ProbeCount count, ProbeLocalDate date) => $"{count.Value}/{date.Value}");
        app.MapGet("/class", (ProbeLabel label) => label.Value);
        app.MapGet("/beside/{page}", (int page, ProbePercentage percentage) => page + percentage.Value);
        app.MapGet("/none/{page}", (int page) => page);
        app.MapPost("/body/{percentage}", (ProbePercentage percentage, CodeHolder holder) => $"{percentage.Value}/{holder.Code.Value}");
    }

    private sealed record Row(string Path, string? Errors = null, (string Name, string Value)? Header = null, string? Body = null);

    private static readonly Dictionary<string, Row> Rows = new()
    {
        ["a route value that binds"] = new("/route/5"),
        ["a route value Create refuses"] = new("/route/101", """{"percentage":["OutOfRange"]}"""),
        ["a route value the wrapped type cannot read"] = new($"/route/{Secret}", """{"percentage":["Unreadable"]}"""),
        ["a query value that binds"] = new("/query?percentage=5"),
        ["a query value Create refuses"] = new("/query?percentage=101", """{"percentage":["OutOfRange"]}"""),
        ["a query value the wrapped type cannot read"] = new($"/query?percentage={Secret}", """{"percentage":["Unreadable"]}"""),
        ["a required query value that is missing"] = new("/query"),
        ["a query value given twice"] = new("/query?percentage=5&percentage=6", """{"percentage":["Unreadable"]}"""),
        ["an optional query value that is missing"] = new("/optional"),
        ["an optional query value that binds"] = new("/optional?percentage=5"),
        ["an optional query value Create refuses"] = new("/optional?percentage=101", """{"percentage":["OutOfRange"]}"""),
        ["a query value under another name"] = new("/named?p=101", """{"p":["OutOfRange"]}"""),
        ["a query value under the parameter's name, which the endpoint does not read"] = new("/named?percentage=101&p=5"),
        ["a route value under another name"] = new("/routed/abc", """{"value":["NotUpperCase"]}"""),
        ["a route value under another name that binds"] = new("/routed/ABC"),
        ["a header that binds"] = new("/header", Header: ("X-Percentage", "5")),
        ["a header Create refuses"] = new("/header", """{"X-Percentage":["OutOfRange"]}""", Header: ("X-Percentage", "101")),
        ["a header that is missing"] = new("/header"),
        ["a query list that binds"] = new("/list?percentages=1&percentages=2"),
        ["a query list with one refused element"] = new("/list?percentages=1&percentages=101", """{"percentages":["OutOfRange"]}"""),
        ["a query list with two refused elements"] = new($"/list?percentages=101&percentages=2&percentages={Secret}", """{"percentages":["OutOfRange","Unreadable"]}"""),
        ["a header list that binds"] = new("/header-list", Header: ("X-Percentages", "1, 2")),
        ["a header list with a refused element"] = new("/header-list", """{"X-Percentages":["OutOfRange"]}""", Header: ("X-Percentages", "1, 101")),
        ["three values that bind"] = new("/several/0199aaaa-0000-7000-8000-000000000000?percentage=5&code=ABC"),
        ["three values, all refused"] = new($"/several/{Secret}?percentage=101&code=ab", """{"id":["Unreadable"],"percentage":["OutOfRange"],"code":["TooShort"]}"""),
        ["three values, one refused"] = new("/several/0199aaaa-0000-7000-8000-000000000000?percentage=5&code=abc", """{"code":["NotUpperCase"]}"""),
        ["value objects that refuse nothing, read"] = new("/plain?count=5&date=2026-12-03"),
        ["value objects that refuse nothing, unreadable"] = new($"/plain?count={Secret}&date={Secret}", """{"count":["Unreadable"],"date":["Unreadable"]}"""),
        ["a class value object"] = new("/class?label=anything"),
        ["a value object beside a refused int"] = new("/beside/abc?percentage=5"),
        ["a refused value object beside a refused int"] = new("/beside/abc?percentage=101", """{"percentage":["OutOfRange"]}"""),
        ["an endpoint without a value object"] = new("/none/abc"),
        ["a route value refused beside a body"] = new("/body/101", """{"percentage":["OutOfRange"]}""", Body: """{"code":"ABC"}"""),
        ["a route value that binds beside a body"] = new("/body/5", Body: """{"code":"ABC"}"""),
    };

    public static TheoryData<string> RowNames => [.. Rows.Keys];

    private static async Task<WebApplication> HostAsync(bool filter, string environment = "Production", Action<WebApplicationBuilder>? configure = null)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = environment });
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Services.AddProblemDetails();
        configure?.Invoke(builder);

        var app = builder.Build();
        var group = app.MapGroup("");
        if (filter) group.WithValueObjectFaults();
        Map(group);
        await app.StartAsync(TestContext.Current.CancellationToken);

        return app;
    }

    private static async Task<(HttpStatusCode Status, string? MediaType, string Body)> SendAsync(WebApplication app, Row row)
    {
        using var request = new HttpRequestMessage(row.Body is null ? HttpMethod.Get : HttpMethod.Post, row.Path);
        if (row.Header is var (name, value)) request.Headers.Add(name, value);
        if (row.Body is not null) request.Content = new StringContent(row.Body, System.Text.Encoding.UTF8, "application/json");

        using var response = await app.GetTestClient().SendAsync(request, TestContext.Current.CancellationToken);

        return (response.StatusCode, response.Content.Headers.ContentType?.MediaType, await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    [Theory]
    [MemberData(nameof(RowNames))]
    public async Task A_refused_value_answers_its_fault_and_every_other_request_is_answered_as_without_the_filter(string name)
    {
        var row = Rows[name];

        await using var plain = await HostAsync(filter: false);
        await using var filtered = await HostAsync(filter: true);

        var before = await SendAsync(plain, row);
        var after = await SendAsync(filtered, row);

        after.Status.ShouldBe(before.Status, name);

        if (row.Errors is null)
        {
            after.ShouldBe(before, name);
            return;
        }

        before.Status.ShouldBe(HttpStatusCode.BadRequest, name);
        before.Body.ShouldBeEmpty(name);

        after.MediaType.ShouldBe("application/problem+json", name);

        var problem = JsonNode.Parse(after.Body)!.AsObject();
        problem["status"]!.GetValue<int>().ShouldBe(400);
        problem["title"]!.GetValue<string>().ShouldBe("One or more validation errors occurred.");
        problem["errors"]!.ToJsonString().ShouldBe(row.Errors, name);

        after.Body.ShouldNotContain("SECRET", Case.Insensitive, name);
    }

    /// <summary>The problem is written by the host's problem details service, so what the host adds to every problem is in this one.</summary>
    [Fact]
    public async Task The_host_s_CustomizeProblemDetails_sees_the_problem()
    {
        await using var app = await HostAsync(filter: true, configure: builder => builder.Services.AddProblemDetails(options =>
            options.CustomizeProblemDetails = context => context.ProblemDetails.Extensions["service"] = "orders"));

        var answer = await SendAsync(app, Rows["a route value Create refuses"]);

        JsonNode.Parse(answer.Body)!["service"]!.GetValue<string>().ShouldBe("orders");
    }

    /// <summary>
    /// Under Native AOT a validation problem is written through the problem details service or not at all, so a host
    /// without it answers no request, from the first, where the first refused value would have been a 500 long after.
    /// The endpoints are built on the first request, and the refusal is thrown there. A host whose endpoints the
    /// filter has nothing to say about asks for nothing.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_host_without_problem_details_answers_no_request_and_is_told_what_to_call(bool valueObject)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = Environments.Production });
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();

        await using var app = builder.Build();
        var group = app.MapGroup("").WithValueObjectFaults();
        group.MapGet("/none/{page}", (int page) => page);
        if (valueObject) group.MapGet("/route/{percentage}", (ProbePercentage percentage) => percentage.Value);
        await app.StartAsync(TestContext.Current.CancellationToken);

        if (!valueObject)
        {
            (await app.GetTestClient().GetAsync("/none/5", TestContext.Current.CancellationToken)).StatusCode.ShouldBe(HttpStatusCode.OK);
            return;
        }

        var refusal = await Should.ThrowAsync<InvalidOperationException>(() => app.GetTestClient().GetAsync("/route/5", TestContext.Current.CancellationToken));
        refusal.Message.ShouldStartWith("WithValueObjectFaults() answers a refused value with problem details, and the host has not called AddProblemDetails().");
        refusal.Message.ShouldEndWith("README.md#why-a-route-or-query-value-was-refused");
    }

    /// <summary>
    /// <c>Development</c> turns <c>ThrowOnBadRequest</c> on, and the framework then throws before any filter runs
    /// (KB-092): the developer exception page answers. With it off, the filter answers as in production.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task In_Development_the_filter_answers_once_ThrowOnBadRequest_is_off(bool off)
    {
        await using var app = await HostAsync(filter: true, Environments.Development, builder =>
        {
            if (off) builder.Services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = false);
        });

        var answer = await SendAsync(app, Rows["a query value Create refuses"]);

        answer.Status.ShouldBe(HttpStatusCode.BadRequest);

        if (off) JsonNode.Parse(answer.Body)!["errors"]!.ToJsonString().ShouldBe("""{"percentage":["OutOfRange"]}""");
        else answer.Body.ShouldNotContain("OutOfRange");   // the developer exception page's answer, with the framework's exception
    }

    /// <summary>On one endpoint, the others stay as they were.</summary>
    [Fact]
    public async Task On_one_endpoint_it_answers_for_that_endpoint_alone()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = Environments.Production });
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Services.AddProblemDetails();

        await using var app = builder.Build();
        app.MapGet("/with/{percentage}", (ProbePercentage percentage) => percentage.Value).WithValueObjectFaults().ProducesValidationProblem();   // the README's line for the document
        app.MapGroup("/group").WithValueObjectFaults().ProducesValidationProblem();
        app.MapGet("/without/{percentage}", (ProbePercentage percentage) => percentage.Value);
        await app.StartAsync(TestContext.Current.CancellationToken);

        (await SendAsync(app, new("/with/101"))).Body.ShouldContain("OutOfRange");
        (await SendAsync(app, new("/without/101"))).Body.ShouldBeEmpty();
    }

    /// <summary>
    /// A request that bound is not parsed again: the filter compares the status and calls on. A refused one is parsed
    /// once more, and that is the whole cost.
    /// </summary>
    [Fact]
    public async Task A_request_that_bound_is_not_parsed_again()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = Environments.Production });
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Services.AddProblemDetails();

        await using var app = builder.Build();
        app.MapGet("/counted", (Counted value) => value.Number).WithValueObjectFaults();
        await app.StartAsync(TestContext.Current.CancellationToken);

        Counted.Parses = 0;
        (await SendAsync(app, new("/counted?value=5"))).Body.ShouldBe("5");
        Counted.Parses.ShouldBe(1);

        Counted.Parses = 0;
        JsonNode.Parse((await SendAsync(app, new("/counted?value=abc"))).Body)!["errors"]!.ToJsonString().ShouldBe("""{"value":["Unreadable"]}""");
        Counted.Parses.ShouldBeGreaterThan(1);
    }

    /// <summary>
    /// A type that parses and counts it, found as a value object is: by the attribute. Written by hand, since no
    /// generated type can count.
    /// </summary>
    [GeneratedParsable<Counted>]
    private readonly record struct Counted(int Number) : IParsable<Counted>
    {
        public static int Parses;

        public static Counted Parse(string s, IFormatProvider? provider) => TryParse(s, provider, out var result) ? result : throw new FormatException("Counted could not read the input.");

        public static bool TryParse(string? s, IFormatProvider? provider, out Counted result)
        {
            Parses++;
            result = int.TryParse(s, provider, out var number) ? new(number) : default;
            return s is not null && int.TryParse(s, provider, out _);
        }
    }
}
