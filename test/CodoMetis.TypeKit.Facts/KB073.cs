using System.Net.ServerSentEvents;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.OpenApi;

namespace CodoMetis.TypeKit.Facts;

/// <summary>
/// design/knowledge/KB-073: ASP.NET Core 11 describes a server-sent events response over <c>SseItem&lt;T&gt;</c> by one
/// event's shape, an object of <c>data</c>, <c>event</c> and <c>id</c> whose <c>data</c> is <c>T</c>'s schema: as
/// <c>itemSchema</c> in an OpenAPI 3.2 document and as the extension <c>x-oai-itemSchema</c> in 3.1 and 3.0. ASP.NET
/// Core 10 describes it by the <c>SseItem&lt;T&gt;</c> type, a component.
/// </summary>
public sealed class KB073
{
    public sealed record Tick(int Count);

    private static async IAsyncEnumerable<SseItem<Tick>> Ticks()
    {
        yield return new SseItem<Tick>(new Tick(1));
        await Task.CompletedTask;
    }

    private static async Task<JsonObject> MediaAsync(OpenApiSpecVersion version)
    {
        var document = await FactHost.DocumentAsync(version, [], minimal: app => app.MapGet("/kb071", () => TypedResults.ServerSentEvents(Ticks())));

        return document["paths"]!["/kb071"]!["get"]!["responses"]!["200"]!["content"]!["text/event-stream"]!.AsObject();
    }

#if NET11_0_OR_GREATER
    private const string Event = """{"required":["data"],"type":"object","properties":{"data":{"$ref":"#/components/schemas/Tick"},"event":{"type":"string"},"id":{"type":"string"}}}""";

    [Fact]
    public async Task On_11_a_3_2_document_holds_the_event_as_itemSchema() =>
        (await MediaAsync(OpenApiSpecVersion.OpenApi3_2)).ToJsonString().ShouldBe($$"""{"itemSchema":{{Event}}}""");

    [Theory]
    [InlineData(OpenApiSpecVersion.OpenApi3_1)]
    [InlineData(OpenApiSpecVersion.OpenApi3_0)]
    public async Task On_11_a_document_below_3_2_holds_it_as_an_extension(OpenApiSpecVersion version) =>
        (await MediaAsync(version)).ToJsonString().ShouldBe($$"""{"x-oai-itemSchema":{{Event}}}""");
#else
    [Theory]
    [InlineData(OpenApiSpecVersion.OpenApi3_1)]
    [InlineData(OpenApiSpecVersion.OpenApi3_0)]
    public async Task On_10_the_response_is_the_SseItem_type_s_component(OpenApiSpecVersion version) =>
        (await MediaAsync(version)).ToJsonString().ShouldBe("""{"schema":{"$ref":"#/components/schemas/SseItemOfTick"}}""");
#endif
}
