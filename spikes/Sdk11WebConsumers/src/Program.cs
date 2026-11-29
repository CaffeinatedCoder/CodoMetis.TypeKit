using System.Text.Json.Nodes;
#if OPENAPI
using CodoMetis.TypeKit;
#endif
using Shop;

// A host that asks itself: a route that binds the value object, and, with OpenAPI, its own document.
var builder = WebApplication.CreateBuilder(args);
builder.WebHost.UseUrls("http://127.0.0.1:0");
builder.Logging.ClearProviders();
#if OPENAPI
builder.Services.AddOpenApi(options => options.AddTypeKit());
#endif

await using var app = builder.Build();
#if OPENAPI
app.MapOpenApi();
#endif
app.MapGet("/orders/{id}", (OrderId id) => new OrderView(id));
await app.StartAsync();

using var http = new HttpClient { BaseAddress = new Uri(app.Urls.First()) };
Console.WriteLine($"runtime={Environment.Version}");
Console.WriteLine($"bound={(int)(await http.GetAsync($"/orders/{Guid.NewGuid()}")).StatusCode}");
#if OPENAPI
var response = await http.GetAsync("/openapi/v1.json");
Console.WriteLine($"openapi={(int)response.StatusCode}");
if (response.IsSuccessStatusCode)
{
    var document = JsonNode.Parse(await response.Content.ReadAsStringAsync())!;
    Console.WriteLine($"openapi-component={document["components"]?["schemas"]?["OrderId"]?.ToJsonString() ?? "missing"}");
}
#endif
await app.StopAsync();

public sealed record OrderView(OrderId Id);
