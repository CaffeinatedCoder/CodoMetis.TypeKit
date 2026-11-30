using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.OpenApi;

namespace CodoMetis.TypeKit.Facts;

/// <summary>
/// design/knowledge/KB-061: an operation that declares 200, 409, 404 and 202, in that order, is written with its
/// responses in that order by ASP.NET Core 10 and ascending by ASP.NET Core 11.
/// </summary>
public sealed class KB061
{
    [Fact]
    public async Task An_operation_s_statuses_are_written_as_declared_on_10_and_ascending_on_11()
    {
        var document = await FactHost.DocumentAsync(OpenApiSpecVersion.OpenApi3_1, [], minimal: app =>
            app.MapGet("/kb061", () => Results.Ok()).Produces(200).Produces(409).Produces(404).Produces(202));

        var statuses = document["paths"]!["/kb061"]!["get"]!["responses"]!.AsObject().Select(response => response.Key).ToArray();

#if NET11_0_OR_GREATER
        statuses.ShouldBe(["200", "202", "404", "409"]);
#else
        statuses.ShouldBe(["200", "409", "404", "202"]);
#endif
    }
}
