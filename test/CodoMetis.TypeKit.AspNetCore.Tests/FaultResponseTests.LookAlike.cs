using CodoMetis.TypeKit.AspNetCore;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace CodoMetis.TypeKit.AspNetCore.Tests;

/// <summary>
/// A type declared beside the problem that has every member name of <see cref="ProblemDetails"/> and one of its
/// own (#370). Inlined, a schema carries no name of the type it was made for, and the transformer told the problem
/// by those names: the other type got <c>fault</c> and <c>rule</c>, which it never writes.
/// </summary>
public sealed partial class FaultResponseTests
{
    /// <summary>An error body of the host's own, shaped like a problem, with a member no problem has.</summary>
    public sealed record LegacyError(string? Type, string? Title, int? Status, string? Detail, string? Instance, bool Retryable);

    public static TheoryData<string, OpenApiSpecVersion, string, bool> LookAlikes()
    {
        var data = new TheoryData<string, OpenApiSpecVersion, string, bool>();
        foreach (var host in (string[])[Minimal, Mvc])
        foreach (var version in OpenApiVersions.Every)
        foreach (var inlined in (string[])["nothing", "the problem", "everything"])
        foreach (var problemFirst in (bool[])[true, false])
            data.Add(host, version, inlined, problemFirst);

        return data;
    }

    /// <summary>
    /// Decision 95's input class: host × document version × what the host inlines × the order declared. Whatever
    /// ASP.NET keeps of the two declarations on this target, the schema with <c>retryable</c> says neither
    /// <c>fault</c> nor <c>rule</c>, and each problem it wrote says both.
    /// </summary>
    [Theory]
    [MemberData(nameof(LookAlikes))]
    public async Task A_type_with_a_problem_s_member_names_gets_neither_fault_nor_rule(string host, OpenApiSpecVersion version, string inlined, bool problemFirst)
    {
        await using var app = await StartAsync(
            services: MapOrderProblemTypes,
            openApi: options => options.CreateSchemaReferenceId = info =>
                inlined == "everything" || (inlined == "the problem" && typeof(ProblemDetails).IsAssignableFrom(info.Type)) ? null : OpenApiOptions.CreateDefaultSchemaReferenceId(info),
            version: version,
            mvc: host == Mvc,
            controllers: host == Mvc ? [problemFirst ? typeof(ProblemThenLegacy) : typeof(LegacyThenProblem)] : null,
            endpoints: host == Mvc
                ? null
                : app =>
                {
                    var endpoint = app.MapGet("/declared/{id:int}", (int id) => Find(id).ToHttpResult());
                    if (problemFirst) endpoint.Produces<ProblemDetails>(404).Produces<LegacyError>(404);
                    else endpoint.Produces<LegacyError>(404).Produces<ProblemDetails>(404);
                },
            controls: false,
            orders: false,
            typeKit: true);

        var document = await DocumentAsync(app);
        var schemas = SchemasOf(Responses(document, "/declared/{id}", "get")["404"].ShouldNotBeNull(), document).Where(schema => schema["properties"] is JsonObject).ToList();

        schemas.ShouldNotBeEmpty();

        foreach (var schema in schemas)
        {
            var properties = schema["properties"]!.AsObject();

            if (properties.ContainsKey("retryable"))
            {
                properties.ContainsKey("fault").ShouldBeFalse(schema.ToJsonString());
                properties.ContainsKey("rule").ShouldBeFalse(schema.ToJsonString());
            }
            else
            {
                IsProblem(schema).ShouldBeTrue(schema.ToJsonString());
                properties.ContainsKey("fault").ShouldBeTrue(schema.ToJsonString());
                properties.ContainsKey("rule").ShouldBeTrue(schema.ToJsonString());
            }
        }
    }

#if NET11_0_OR_GREATER
    /// <summary>The control: on ASP.NET Core 11 with everything inlined, both declarations are there, so the theory above judges both.</summary>
    [Fact]
    public async Task Inlined_on_ASP_NET_Core_11_the_problem_and_its_look_alike_are_both_alternatives()
    {
        await using var app = await StartAsync(services: MapOrderProblemTypes, controls: false, orders: false, typeKit: true,
            openApi: options => options.CreateSchemaReferenceId = _ => null,
            endpoints: app => app.MapGet("/declared/{id:int}", (int id) => Find(id).ToHttpResult()).Produces<ProblemDetails>(404).Produces<LegacyError>(404));

        var document = await DocumentAsync(app);
        var schemas = SchemasOf(Responses(document, "/declared/{id}", "get")["404"]!, document).Where(schema => schema["properties"] is JsonObject).ToList();

        schemas.Count(schema => schema["properties"]!.AsObject().ContainsKey("retryable")).ShouldBe(1);
        schemas.Count(schema => !schema["properties"]!.AsObject().ContainsKey("retryable")).ShouldBe(1);
    }
#endif

    [ApiController]
    public sealed class ProblemThenLegacy : ControllerBase
    {
        [HttpGet("/declared/{id:int}"), ProducesResponseType<ProblemDetails>(404), ProducesResponseType<LegacyError>(404)]
        public Results<Ok<Order>, FaultProblem<OrderFault>> Get(int id) => Find(id).ToHttpResult();
    }

    [ApiController]
    public sealed class LegacyThenProblem : ControllerBase
    {
        [HttpGet("/declared/{id:int}"), ProducesResponseType<LegacyError>(404), ProducesResponseType<ProblemDetails>(404)]
        public Results<Ok<Order>, FaultProblem<OrderFault>> Get(int id) => Find(id).ToHttpResult();
    }
}
