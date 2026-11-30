using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.OpenApi;

namespace CodoMetis.TypeKit.Facts;

/// <summary>
/// design/knowledge/KB-072: of several types an endpoint declares for one status, ASP.NET Core 10 writes the last, and
/// ASP.NET Core 11 writes every one: each media type an entry of the response's content, and several types under one
/// media type an <c>anyOf</c> of them, in MVC as in a minimal API.
/// </summary>
public sealed class KB072
{
    public sealed record Order(int Id);

    [ApiController]
    public sealed class DeclaringController : ControllerBase
    {
        [HttpGet("/kb070/mvc"), ProducesResponseType<ProblemDetails>(404), ProducesResponseType<Order>(404)]
        public IActionResult Get() => Ok();
    }

    private static async Task<JsonNode> NotFoundAsync(string path)
    {
        var document = await FactHost.DocumentAsync(OpenApiSpecVersion.OpenApi3_1, [typeof(DeclaringController)], minimal: app =>
        {
            app.MapGet("/kb070/one-media-type", () => Results.Ok()).Produces<ProblemDetails>(404).Produces<Order>(404);
            app.MapGet("/kb070/two-media-types", () => Results.Ok()).Produces<ProblemDetails>(404).Produces<string>(404, "text/plain");
        });

        return document["paths"]![path]!["get"]!["responses"]!["404"]!["content"]!;
    }

    [Theory]
    [InlineData("/kb070/one-media-type")]
    [InlineData("/kb070/mvc")]
    public async Task Two_types_under_one_media_type_are_the_last_on_10_and_an_anyOf_on_11(string path)
    {
        var schema = (await NotFoundAsync(path))["application/json"]!["schema"]!;

#if NET11_0_OR_GREATER
        schema.ToJsonString().ShouldBe("""{"anyOf":[{"$ref":"#/components/schemas/Order"},{"$ref":"#/components/schemas/ProblemDetails"}]}""");
#else
        schema.ToJsonString().ShouldBe("""{"$ref":"#/components/schemas/Order"}""");
#endif
    }

    [Fact]
    public async Task Two_media_types_are_the_last_on_10_and_an_entry_each_on_11()
    {
        var content = (await NotFoundAsync("/kb070/two-media-types")).AsObject();

#if NET11_0_OR_GREATER
        content.Select(media => media.Key).ShouldBe(["application/json", "text/plain"]);
        content["application/json"]!["schema"]!.ToJsonString().ShouldBe("""{"$ref":"#/components/schemas/ProblemDetails"}""");
#else
        content.Select(media => media.Key).ShouldBe(["text/plain"]);
#endif
    }
}
