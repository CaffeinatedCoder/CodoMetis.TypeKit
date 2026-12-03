// C# 15 unions and ASP.NET Core 11's description of them are .NET 11's: the net10.0 run has nothing to describe.
#if NET11_0_OR_GREATER
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace CodoMetis.TypeKit.AspNetCore.Tests.Net11;

public sealed class UnionNode { public Patch<NodeOrLeaf> Next { get; init; } }

public union NodeOrLeaf(UnionNode, int);

/// <summary>
/// A patch whose argument is a union with a case that patches the union again (#365): the union's cases are walked with
/// TypeKit's transformers, the patch's among them, so the cycle closes through a case. The document is made, and the
/// level that repeats is <c>{}</c>.
/// </summary>
public sealed class RecursivePatchThroughUnionTests
{
    [Fact]
    public async Task A_patch_that_reaches_itself_through_a_union_case_makes_a_document()
    {
        var document = await ProbeHost.DocumentAsync(
            openApi =>
            {
                RecursionWatchdog.Add(openApi, type => type == typeof(UnionNode) || type == typeof(NodeOrLeaf));
                openApi.AddTypeKit();
            },
            endpoints: app => app.MapPatch("/recursive/union", (UnionNode body) => Results.NoContent()));

        var body = document.Resolve(document.Root["paths"]!["/recursive/union"]!["patch"]!["requestBody"]!["content"]!["application/json"]!["schema"]!);
        body["properties"]!["next"]!["description"]!.GetValue<string>().ShouldStartWith("A JSON Merge Patch field", customMessage: body.ToJsonString());
    }
}
#endif
