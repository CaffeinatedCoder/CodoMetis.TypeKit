using System.Text;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Mvc;
using RejectedParameterFaults;

#if AOT
const string Compiled = "the Request Delegate Generator, published with Native AOT";
#elif RDG
const string Compiled = "the Request Delegate Generator";
#else
const string Compiled = "RequestDelegateFactory";
#endif

Console.WriteLine($"ASP.NET Core {typeof(WebApplication).Assembly.GetName().Version} ({System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription}), endpoints compiled by {Compiled}");

#if AOT
// The route that needs nothing new in the base package: the value object's generated type converter, from its Type.
try
{
    var converter = System.ComponentModel.TypeDescriptor.GetConverter(typeof(Quantity));
    Console.WriteLine($"TypeDescriptor.GetConverter(typeof(Quantity)) -> {converter.GetType().Name}");
    converter.ConvertFromInvariantString("0");
}
catch (Exception exception)
{
    Console.WriteLine($"TypeDescriptor route -> {exception.GetType().Name}: {exception.Message}");
}
#endif

foreach (var environment in new[] { Environments.Production, Environments.Development })
foreach (var filter in new[] { "none", "watching", "answering", "none with AddProblemDetails", "candidate", "candidate with AddProblemDetails", "candidate with AddProblemDetails and ThrowOnBadRequest off" })
    await RunAsync(environment, filter);

return;

static async Task RunAsync(string environment, string filter)
{
    Console.WriteLine($"==> {environment}, filter: {filter}");
    var seen = new List<string>();

    var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { EnvironmentName = environment });
    builder.Logging.ClearProviders();
    builder.WebHost.UseUrls("http://127.0.0.1:0");
    builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.TypeInfoResolverChain.Insert(0, HostJson.Default));

    if (filter.Contains("AddProblemDetails")) builder.Services.AddProblemDetails();
    if (filter.Contains("ThrowOnBadRequest off")) builder.Services.Configure<Microsoft.AspNetCore.Routing.RouteHandlerOptions>(options => options.ThrowOnBadRequest = false);

    var app = builder.Build();
    var group = app.MapGroup("");

    if (filter.StartsWith("candidate")) group.WithRejectedValueFaults();
    else if (!filter.StartsWith("none"))
    {
        group.AddEndpointFilter(async (context, next) =>
        {
            var status = context.HttpContext.Response.StatusCode;
            var arguments = string.Join(", ", context.Arguments.Select(argument => argument?.ToString() ?? "null"));
            seen.Add($"filter: status {status}, arguments [{arguments}]");

            if (filter == "answering" && status == StatusCodes.Status400BadRequest)
                return Results.Problem(statusCode: 400, title: "the filter answered");

            var result = await next(context);
            seen.Add($"filter: next returned {result ?? "null"}, status {context.HttpContext.Response.StatusCode}");
            return result;
        });
    }

    group.MapGet("/route/{seats}", (Quantity seats) => { seen.Add("handler ran"); return seats.Value; });
    group.MapGet("/query", (Quantity seats) => { seen.Add("handler ran"); return seats.Value; });
    group.MapGet("/optional", (Quantity? seats) => { seen.Add("handler ran"); return seats?.Value ?? -1; });
    group.MapGet("/header", ([FromHeader(Name = "X-Seats")] Quantity seats) => { seen.Add("handler ran"); return seats.Value; });
    group.MapGet("/two/{id}", (OrderId id, Quantity seats, Email email) => { seen.Add("handler ran"); return seats.Value; });
    group.MapGet("/list", (Quantity[] seats) => { seen.Add("handler ran"); return seats.Length; });
    group.MapPost("/body", (Signup signup) => { seen.Add("handler ran"); return signup.Email.Value; });
    await app.StartAsync();

    var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();
    using var client = new HttpClient { BaseAddress = new Uri(address) };

    (string Name, string Method, string Path, string? Body, string? Header)[] requests =
    [
        ("a route value that binds", "GET", "/route/5", null, null),
        ("a route value Create refuses", "GET", "/route/0", null, null),
        ("a route value the wrapped type cannot read", "GET", "/route/abc", null, null),
        ("a query value Create refuses", "GET", "/query?seats=0", null, null),
        ("a required query value that is missing", "GET", "/query", null, null),
        ("an optional query value Create refuses", "GET", "/optional?seats=500", null, null),
        ("a header value Create refuses", "GET", "/header", null, "0"),
        ("a route and two query values, all refused", "GET", "/two/not-a-guid?seats=0&email=nobody", null, null),
        ("a query list with one refused element", "GET", "/list?seats=1&seats=0", null, null),
        ("a body that binds", "POST", "/body", """{"email":"a@b.test","name":"Ann","seats":1}""", null),
        ("a body whose value object refuses", "POST", "/body", """{"email":"nobody","name":"Ann","seats":1}""", null),
        ("a malformed body", "POST", "/body", """{"email":""", null),
        ("a missing body", "POST", "/body", "", null),
        ("a body of another content type", "POST", "/body", "text", null),
    ];

    foreach (var (name, method, path, body, header) in requests)
    {
        seen.Clear();
        var request = new HttpRequestMessage(new HttpMethod(method), path);
        if (header is not null) request.Headers.Add("X-Seats", header);
        if (body == "text") request.Content = new StringContent("hello", Encoding.UTF8, "text/plain");
        else if (body is { Length: > 0 }) request.Content = new StringContent(body, Encoding.UTF8, "application/json");
        else if (body is not null) request.Content = new ByteArrayContent([]) { Headers = { ContentType = new("application/json") } };

        using var response = await client.SendAsync(request);
        var text = await response.Content.ReadAsStringAsync();
        text = text.Replace(" See https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/main/src/CodoMetis.TypeKit/README.md#a-value-object-refused-a-value", "")
                   .Replace(" See https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/main/src/CodoMetis.TypeKit/README.md#a-value-object-could-not-read-the-input", "");
        if (text.Length > 150 && !text.Contains("errors")) text = text[..150] + "…";
        Console.WriteLine($"  {name}: {method} {path} -> {(int)response.StatusCode} {response.Content.Headers.ContentType?.MediaType} {text.ReplaceLineEndings(" ")}");
        foreach (var line in seen) Console.WriteLine($"      {line}");
    }

    await app.StopAsync();
    await app.DisposeAsync();
}

[System.Text.Json.Serialization.JsonSerializable(typeof(int))]
[System.Text.Json.Serialization.JsonSerializable(typeof(Signup))]
internal sealed partial class HostJson : System.Text.Json.Serialization.JsonSerializerContext;
