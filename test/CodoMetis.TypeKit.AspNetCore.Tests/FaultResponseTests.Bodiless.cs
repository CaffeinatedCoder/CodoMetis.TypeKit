using CodoMetis.TypeKit.AspNetCore;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.OpenApi;

namespace CodoMetis.TypeKit.AspNetCore.Tests;

/// <summary>
/// A status a fault answers that the endpoint also declares without a body: <c>Produces(401)</c>,
/// <c>[ProducesResponseType(401)]</c>, or a bodiless typed result such as <see cref="UnauthorizedHttpResult"/> among
/// its results. The endpoint answers the status with a problem on the fault's path, so the document says so.
/// </summary>
public sealed partial class FaultResponseTests
{
    private const string Declared = "/declared/{id:int}";

    /// <summary><see cref="OrderFault.NotYours"/> is a 401 here, the status the declarations below declare bodiless.</summary>
    private static void MapNotYoursUnauthorized(IServiceCollection services) =>
        services.AddFaultResponses<OrderFault>(fault =>
            FaultResponse.Status(fault switch
            {
                OrderFault.NotFound => StatusCodes.Status404NotFound,
                OrderFault.AlreadyShipped => StatusCodes.Status409Conflict,
                _ => StatusCodes.Status401Unauthorized,
            }).WithType(new Uri($"https://problems.example/{fault}")));

    private static Results<Results<Ok<Order>, FaultProblem<OrderFault>>, UnauthorizedHttpResult> FindOrRefuse(int id) =>
        id == 0 ? TypedResults.Unauthorized() : Find(id).ToHttpResult();

    private sealed record BodilessDeclared(Action<WebApplication>? Minimal, Type? Controller);

    /// <summary>Every way an endpoint declares the 401 its fault answers without a body, on a minimal API and on an action.</summary>
    private static readonly Dictionary<string, BodilessDeclared> BodilessAtOneStatus = new()
    {
        ["Produces(401)"] = new(app => app.MapGet(Declared, (int id) => Find(id).ToHttpResult()).Produces(StatusCodes.Status401Unauthorized), null),
        ["Produces(401) with a content type"] = new(
            app => app.MapGet(Declared, (int id) => Find(id).ToHttpResult()).Produces(StatusCodes.Status401Unauthorized, contentType: "application/json"), null),
        ["[ProducesResponseType(401)]"] = new(
            app => app.MapGet(Declared, [ProducesResponseType(StatusCodes.Status401Unauthorized)] (int id) => Find(id).ToHttpResult()),
            typeof(DeclaresBodiless)),
        ["an UnauthorizedHttpResult among the results"] = new(app => app.MapGet(Declared, FindOrRefuse), typeof(AnswersUnauthorized)),
    };

    public static TheoryData<string, string, OpenApiSpecVersion, bool> Bodiless()
    {
        var data = new TheoryData<string, string, OpenApiSpecVersion, bool>();
        foreach (var (declared, hosts) in BodilessAtOneStatus)
        foreach (var host in (string[])[Minimal, Mvc])
        foreach (var version in OpenApiVersions.Every)
        foreach (var inline in (bool[])[false, true])
        {
            if ((host == Minimal ? (object?)hosts.Minimal : hosts.Controller) is not null) data.Add(declared, host, version, inline);
        }

        return data;
    }

    /// <summary>
    /// The 401 is the one the endpoint gets where it declares nothing for the status: the problem, with its
    /// description. On ASP.NET Core 11 an <see cref="UnauthorizedHttpResult"/> among the results declared the 401,
    /// and the transformer kept the bodiless response, so the operation's only error response had no problem
    /// (issue 312). Decision 95's input class: how the bodiless status is declared × host × document version × a
    /// host that inlines the problem schema.
    /// </summary>
    [Theory]
    [MemberData(nameof(Bodiless))]
    public async Task A_fault_s_status_the_endpoint_declares_without_a_body_is_its_problem_response(
        string declared, string host, OpenApiSpecVersion version, bool inline)
    {
        var withDeclaration = Responses(await DocumentAsync(declare: true), "/declared/{id}", "get");
        var withoutDeclaration = Responses(await DocumentAsync(declare: false), "/declared/{id}", "get");

        var unauthorized = withDeclaration["401"].ShouldNotBeNull();
        unauthorized["description"]!.GetValue<string>().ShouldBe("Unauthorized. Problem types: https://problems.example/NotYours");
        unauthorized.ToJsonString().ShouldBe(withoutDeclaration["401"]!.ToJsonString());
        withDeclaration.Select(response => response.Key).ShouldBe(["200", "401", "404", "409"]);

        async Task<JsonNode> DocumentAsync(bool declare)
        {
            await using var app = await StartAsync(
                services: MapNotYoursUnauthorized,
                openApi: options =>
                {
                    if (inline) options.CreateSchemaReferenceId = info => typeof(ProblemDetails).IsAssignableFrom(info.Type) ? null : OpenApiOptions.CreateDefaultSchemaReferenceId(info);
                },
                version: version,
                mvc: host == Mvc,
                controllers: host == Mvc ? [declare ? BodilessAtOneStatus[declared].Controller! : typeof(DeclaresNothing)] : null,
                endpoints: host == Mvc ? null
                         : declare ? BodilessAtOneStatus[declared].Minimal
                         : app => app.MapGet(Declared, (int id) => Find(id).ToHttpResult()),
                controls: false,
                orders: false);

            return await FaultResponseTests.DocumentAsync(app);
        }
    }

    /// <summary>
    /// What ASP.NET writes for the declarations above, without TypeKit: a 401 with no content, so the theory is about
    /// one. An <see cref="UnauthorizedHttpResult"/> among the results declares it on ASP.NET Core 11 and not on 10.
    /// </summary>
    [Theory]
    [MemberData(nameof(Bodiless))]
    public async Task ASP_NET_writes_the_declared_status_without_content(string declared, string host, OpenApiSpecVersion version, bool inline)
    {
        _ = inline;
        await using var app = await StartAsync(
            services: MapNotYoursUnauthorized,
            version: version,
            mvc: host == Mvc,
            controllers: host == Mvc ? [BodilessAtOneStatus[declared].Controller!] : null,
            endpoints: host == Mvc ? null : BodilessAtOneStatus[declared].Minimal,
            controls: false,
            orders: false,
            typeKit: false);

        var unauthorized = Responses(await DocumentAsync(app), "/declared/{id}", "get")["401"];

#if !NET11_0_OR_GREATER
        if (declared == "an UnauthorizedHttpResult among the results")
        {
            unauthorized.ShouldBeNull();
            return;
        }
#endif
        unauthorized.ShouldNotBeNull().ToJsonString().ShouldBe("""{"description":"Unauthorized"}""");
    }

    [ApiController]
    public sealed class DeclaresNothing : ControllerBase
    {
        [HttpGet(Declared)]
        public Results<Ok<Order>, FaultProblem<OrderFault>> Get(int id) => Find(id).ToHttpResult();
    }

    /// <summary>
    /// An <see cref="ApiControllerAttribute"/>'s bodiless error status is a <see cref="ProblemDetails"/> unless the
    /// controller says its errors have no type: only then is the 401 bodiless.
    /// </summary>
    [ApiController, ProducesErrorResponseType(typeof(void))]
    public sealed class DeclaresBodiless : ControllerBase
    {
        [HttpGet(Declared), ProducesResponseType(StatusCodes.Status401Unauthorized)]
        public Results<Ok<Order>, FaultProblem<OrderFault>> Get(int id) => Find(id).ToHttpResult();
    }

    [ApiController]
    public sealed class AnswersUnauthorized : ControllerBase
    {
        [HttpGet(Declared)]
        public Results<Results<Ok<Order>, FaultProblem<OrderFault>>, UnauthorizedHttpResult> Get(int id) => FindOrRefuse(id);
    }
}
