using CodoMetis.TypeKit.AspNetCore;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace CodoMetis.TypeKit.AspNetCore.Tests;

/// <summary>
/// Several types declared for one status a fault answers. ASP.NET Core 10 keeps the last declaration; ASP.NET Core
/// 11 keeps every one, each media type an entry of the response's content, and several types under one media type
/// an <c>anyOf</c> of them. The transformer describes <c>fault</c> and <c>rule</c> on the problem among them and on
/// nothing else, and the rest of the response is ASP.NET's.
/// </summary>
public sealed partial class FaultResponseTests
{
    private const string Text = "text/plain";

    private sealed record SeveralDeclared(Action<RouteHandlerBuilder> Minimal, Type Controller);

    /// <summary>What an endpoint may declare for the 404 its fault answers, twice: on a minimal API and on an action.</summary>
    private static readonly Dictionary<string, SeveralDeclared> SeveralAtOneStatus = new()
    {
        ["a problem, then a type, under one media type"] = new(b => b.Produces<ProblemDetails>(404).Produces<Order>(404), typeof(ProblemThenOrder)),
        ["a type, then a problem, under one media type"] = new(b => b.Produces<Order>(404).Produces<ProblemDetails>(404), typeof(OrderThenProblem)),
        ["a validation problem and a type, under one media type"] = new(b => b.Produces<HttpValidationProblemDetails>(404).Produces<Order>(404), typeof(ValidationProblemAndOrder)),
        ["two problems, under one media type"] = new(b => b.Produces<ProblemDetails>(404).Produces<HttpValidationProblemDetails>(404), typeof(TwoProblems)),
        ["a problem as problem+json, and a type"] = new(b => b.ProducesProblem(404).Produces<Order>(404), typeof(ProblemJsonAndOrder)),
        ["a problem, and text"] = new(b => b.Produces<ProblemDetails>(404).Produces<string>(404, Text), typeof(ProblemAndText)),
        ["a type and text, no problem"] = new(b => b.Produces<Order>(404).Produces<string>(404, Text), typeof(OrderAndText)),
    };

    public static TheoryData<string, string, OpenApiSpecVersion, bool> SeveralTypes()
    {
        var data = new TheoryData<string, string, OpenApiSpecVersion, bool>();
        foreach (var declared in SeveralAtOneStatus.Keys)
        foreach (var host in (string[])[Minimal, Mvc])
        foreach (var version in (OpenApiSpecVersion[])[OpenApiSpecVersion.OpenApi3_1, OpenApiSpecVersion.OpenApi3_0, OpenApiSpecVersion.OpenApi2_0])
        foreach (var inline in (bool[])[false, true])
            data.Add(declared, host, version, inline);

        return data;
    }

    /// <summary>
    /// The 404 is ASP.NET's own, whatever it holds on this target, but for <c>fault</c> and <c>rule</c>; those are
    /// on every problem of the response and on nothing that is no problem. On ASP.NET Core 11 they were on the
    /// <c>anyOf</c> of a problem and another type, which said them of the other type too (issue 299). Decision 95's
    /// input class: what is declared × host × document version × a host that inlines the problem schema.
    /// </summary>
    [Theory]
    [MemberData(nameof(SeveralTypes))]
    public async Task Several_types_declared_for_a_fault_s_status_keep_ASP_NET_s_schema_with_fault_and_rule_on_the_problem_alone(
        string declared, string host, OpenApiSpecVersion version, bool inline)
    {
        var withTypeKit = await DeclaredAsync(typeKit: true);
        var aspNet = await DeclaredAsync(typeKit: false);

        var notFound = Responses(withTypeKit, "/declared/{id}", "get")["404"].ShouldNotBeNull();
        var expected = Responses(aspNet, "/declared/{id}", "get")["404"].ShouldNotBeNull();

        // Nothing but a problem says fault or rule, here or in a component the response refers to.
        foreach (var schema in SchemasOf(notFound, withTypeKit).Where(schema => schema["properties"]?["fault"] is not null || schema["properties"]?["rule"] is not null))
            IsProblem(schema).ShouldBeTrue($"fault or rule is described on a schema that is no problem: {schema.ToJsonString()}");

        // Every problem ASP.NET wrote for the status says both, and the description names the problem types.
        var problems = SchemasOf(expected, aspNet).Where(IsProblem).Select(problem => problem.ToJsonString()).ToList();
        var described = SchemasOf(notFound, withTypeKit).Where(IsProblem).ToList();
        described.Count.ShouldBe(problems.Count);
        foreach (var problem in described)
        {
            problem["properties"]!["fault"].ShouldNotBeNull(problem.ToJsonString());
            problem["properties"]!["rule"].ShouldNotBeNull(problem.ToJsonString());
        }

        // 2.0 writes one schema for a response, so a problem the endpoint declares under another media type is in
        // the description alone there.
        if (problems.Count > 0) notFound["description"]!.GetValue<string>().ShouldBe("Not Found. Problem types: https://problems.example/NotFound");
        else if (version != OpenApiSpecVersion.OpenApi2_0) notFound["description"]!.GetValue<string>().ShouldBe("Not Found");

        // And without the two, and the description, the response is ASP.NET's, byte for byte.
        var stripped = notFound.DeepClone();
        foreach (var schema in SchemasOf(stripped, withTypeKit, follow: false))
        {
            if (schema["properties"] is not JsonObject properties) continue;
            properties.Remove("fault");
            properties.Remove("rule");
        }

        stripped["description"] = expected["description"]!.DeepClone();
        stripped.ToJsonString().ShouldBe(expected.ToJsonString());

        async Task<JsonNode> DeclaredAsync(bool typeKit)
        {
            await using var app = await StartAsync(
                services: MapOrderProblemTypes,
                openApi: options =>
                {
                    if (inline) options.CreateSchemaReferenceId = info => typeof(ProblemDetails).IsAssignableFrom(info.Type) ? null : OpenApiOptions.CreateDefaultSchemaReferenceId(info);
                },
                version: version,
                mvc: host == Mvc,
                controllers: host == Mvc ? [SeveralAtOneStatus[declared].Controller] : null,
                endpoints: host == Mvc ? null : app => SeveralAtOneStatus[declared].Minimal(app.MapGet("/declared/{id:int}", (int id) => Find(id).ToHttpResult())),
                controls: false,
                orders: false,
                typeKit: typeKit);

            return await DocumentAsync(app);
        }
    }

    /// <summary>On ASP.NET Core 11 the declarations above do give an <c>anyOf</c>, so the theory is about one there: its control.</summary>
    [Fact]
    public async Task Two_types_under_one_media_type_are_an_anyOf_on_ASP_NET_Core_11_and_the_last_one_on_10()
    {
        await using var app = await StartAsync(services: MapOrderProblemTypes, controls: false, orders: false, typeKit: false,
            endpoints: app => app.MapGet("/declared/{id:int}", (int id) => Find(id).ToHttpResult()).Produces<ProblemDetails>(404).Produces<Order>(404));

        var schema = Responses(await DocumentAsync(app), "/declared/{id}", "get")["404"]!["content"]!["application/json"]!["schema"]!;

#if NET11_0_OR_GREATER
        schema.ToJsonString().ShouldBe("""{"anyOf":[{"$ref":"#/components/schemas/Order"},{"$ref":"#/components/schemas/ProblemDetails"}]}""");
#else
        schema.ToJsonString().ShouldBe("""{"$ref":"#/components/schemas/Order"}""");
#endif
    }

    /// <summary>A problem as the host writes one: <see cref="ProblemDetails"/>'s own members.</summary>
    private static bool IsProblem(JsonNode schema) =>
        schema["properties"] is JsonObject properties && properties.ContainsKey("title") && properties.ContainsKey("status") && properties.ContainsKey("detail") && properties.ContainsKey("instance");

    /// <summary>
    /// Every schema of a response: each media type's (a 2.0 response's own), the alternatives of a composite, and,
    /// with <paramref name="follow"/>, the component a reference names in place of the reference.
    /// </summary>
    private static IEnumerable<JsonNode> SchemasOf(JsonNode response, JsonNode document, bool follow = true)
    {
        var roots = response["content"] is JsonObject content ? content.Select(media => media.Value!["schema"]) : [response["schema"]];

        return roots.Where(root => root is not null).SelectMany(root => Walk(root!));

        IEnumerable<JsonNode> Walk(JsonNode schema)
        {
            if (schema["$ref"] is { } reference)
            {
                if (follow) yield return reference.GetValue<string>()[2..].Split('/').Aggregate(document, (node, step) => node[step]!);
                yield break;
            }

            yield return schema;
            foreach (var keyword in (string[])["anyOf", "oneOf", "allOf"])
            foreach (var alternative in schema[keyword] as JsonArray ?? [])
            foreach (var inner in Walk(alternative!))
                yield return inner;
        }
    }

    [ApiController]
    public sealed class ProblemThenOrder : ControllerBase
    {
        [HttpGet("/declared/{id:int}"), ProducesResponseType<ProblemDetails>(404), ProducesResponseType<Order>(404)]
        public Results<Ok<Order>, FaultProblem<OrderFault>> Get(int id) => Find(id).ToHttpResult();
    }

    [ApiController]
    public sealed class OrderThenProblem : ControllerBase
    {
        [HttpGet("/declared/{id:int}"), ProducesResponseType<Order>(404), ProducesResponseType<ProblemDetails>(404)]
        public Results<Ok<Order>, FaultProblem<OrderFault>> Get(int id) => Find(id).ToHttpResult();
    }

    [ApiController]
    public sealed class ValidationProblemAndOrder : ControllerBase
    {
        [HttpGet("/declared/{id:int}"), ProducesResponseType<HttpValidationProblemDetails>(404), ProducesResponseType<Order>(404)]
        public Results<Ok<Order>, FaultProblem<OrderFault>> Get(int id) => Find(id).ToHttpResult();
    }

    [ApiController]
    public sealed class TwoProblems : ControllerBase
    {
        [HttpGet("/declared/{id:int}"), ProducesResponseType<ProblemDetails>(404), ProducesResponseType<HttpValidationProblemDetails>(404)]
        public Results<Ok<Order>, FaultProblem<OrderFault>> Get(int id) => Find(id).ToHttpResult();
    }

    [ApiController]
    public sealed class ProblemJsonAndOrder : ControllerBase
    {
        [HttpGet("/declared/{id:int}"), ProducesResponseType<ProblemDetails>(404, ProblemJson), ProducesResponseType<Order>(404)]
        public Results<Ok<Order>, FaultProblem<OrderFault>> Get(int id) => Find(id).ToHttpResult();
    }

    [ApiController]
    public sealed class ProblemAndText : ControllerBase
    {
        [HttpGet("/declared/{id:int}"), ProducesResponseType<ProblemDetails>(404), ProducesResponseType<string>(404, Text)]
        public Results<Ok<Order>, FaultProblem<OrderFault>> Get(int id) => Find(id).ToHttpResult();
    }

    [ApiController]
    public sealed class OrderAndText : ControllerBase
    {
        [HttpGet("/declared/{id:int}"), ProducesResponseType<Order>(404), ProducesResponseType<string>(404, Text)]
        public Results<Ok<Order>, FaultProblem<OrderFault>> Get(int id) => Find(id).ToHttpResult();
    }
}
