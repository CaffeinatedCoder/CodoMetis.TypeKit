using System.Net;
using System.Reflection;
using CodoMetis.TypeKit.AspNetCore;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace CodoMetis.TypeKit.AspNetCore.Tests;

/// <summary>
/// A fault enum with an alias, <c>Gone = Missing</c> (#367). The alias is declared, so <c>nameof</c> writes it,
/// and it has the value of another member, which prints the other's name: read back by that printed name, an
/// attribute naming the alias named no member, and the host did not start. An alias is the member whose value it
/// has, wherever a member is named.
/// </summary>
public sealed class FaultAliasTests
{
    public enum LookupFault { Missing = 1, Gone = Missing, Locked = 2 }

    private static Result<int, LookupFault> Find(int id) => id switch
    {
        1 => 1,
        2 => Result.Error(LookupFault.Locked),
        _ => Result.Error(LookupFault.Missing),
    };

    [Theory]
    [InlineData(typeof(AliasController), "/alias", HttpStatusCode.Gone)]
    [InlineData(typeof(AliasBesideItsTargetController), "/beside", HttpStatusCode.Gone)]
    [InlineData(typeof(TargetController), "/target", HttpStatusCode.Gone)]
    public async Task A_status_naming_an_alias_is_the_status_of_the_member_whose_value_it_has(Type controller, string path, HttpStatusCode status)
    {
        await using var app = await StartAsync(mvc: [controller]);

        (await StatusAsync(app, $"{path}/3")).ShouldBe(status);
        (await StatusAsync(app, $"{path}/2")).ShouldBe(HttpStatusCode.Locked);

        Statuses(await DocumentAsync(app), $"{path}/{{id}}").ShouldBe(["200", "410", "423"]);
    }

    /// <summary>
    /// Two statuses for one member are read in order, the last one answering, whether the second names the member
    /// again or by its alias: the alias pair answers as the pair that names <c>Missing</c> twice does.
    /// </summary>
    [Fact]
    public async Task An_alias_and_its_target_with_two_statuses_answer_as_the_member_named_twice_does()
    {
        await using var alias = await StartAsync(mvc: [typeof(AliasWithAnotherStatusController)]);
        await using var twice = await StartAsync(mvc: [typeof(TargetWithTwoStatusesController)]);

        var answered = await StatusAsync(twice, "/twice/3");

        answered.ShouldBeOneOf(HttpStatusCode.Gone, HttpStatusCode.Conflict);
        (await StatusAsync(alias, "/two/3")).ShouldBe(answered);
        Statuses(await DocumentAsync(alias), "/two/{id}").ShouldBe(Statuses(await DocumentAsync(twice), "/twice/{id}"));
    }

    [Fact]
    public async Task A_minimal_endpoint_s_status_for_an_alias_is_its_target_s()
    {
        await using var app = await StartAsync(endpoints: app => app.MapGet("/minimal/{id:int}", (int id) => Find(id).ToHttpResult()).WithFaultStatus(LookupFault.Gone, StatusCodes.Status410Gone));

        (await StatusAsync(app, "/minimal/3")).ShouldBe(HttpStatusCode.Gone);
        Statuses(await DocumentAsync(app), "/minimal/{id}").ShouldBe(["200", "410", "423"]);
    }

    /// <summary>The other place a member is named: left out by its alias, the member is left out.</summary>
    [Fact]
    public async Task A_member_left_out_by_its_alias_is_left_out()
    {
        await using var app = await StartAsync(mvc: [typeof(WithoutAliasController)]);

        Statuses(await DocumentAsync(app), "/without/{id}").ShouldBe(["200", "423"]);
    }

    /// <summary>A member is listed once however many names it has: the host's mapping is asked for it once, and the document says its status once.</summary>
    [Fact]
    public async Task A_member_with_an_alias_is_mapped_and_documented_once()
    {
        var asked = new List<LookupFault>();

        await using var app = await StartAsync(mvc: [typeof(PlainLookupController)], asked: asked);

        asked.ShouldBe([LookupFault.Missing, LookupFault.Locked]);
        Statuses(await DocumentAsync(app), "/plain/{id}").ShouldBe(["200", "404", "423"]);
    }

    [Fact]
    public async Task A_name_no_member_has_still_stops_the_host()
    {
        var refusal = await Should.ThrowAsync<InvalidOperationException>(() => StartAsync(mvc: [typeof(MisnamedLookupController)]));

        refusal.Message.ShouldContain("[FaultStatus<FaultAliasTests.LookupFault>(\"Vanished\", 410)] names no member of FaultAliasTests.LookupFault, on ");
    }

    private static async Task<WebApplication> StartAsync(Action<WebApplication>? endpoints = null, Type[]? mvc = null, List<LookupFault>? asked = null)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = Environments.Production });
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Services.AddOpenApi(options => options.AddTypeKit());
        builder.Services.AddFaultResponses<LookupFault>(fault =>
        {
            asked?.Add(fault);
            return fault == LookupFault.Locked ? StatusCodes.Status423Locked : StatusCodes.Status404NotFound;
        });
        if (mvc is not null)
        {
            builder.Services.AddControllers().ConfigureApplicationPartManager(parts =>
            {
                parts.ApplicationParts.Clear();
                parts.FeatureProviders.Add(new OnlyControllers(mvc));
            });
        }

        var app = builder.Build();
        app.MapOpenApi();
        endpoints?.Invoke(app);
        if (mvc is not null) app.MapControllers();

        try
        {
            await app.StartAsync(TestContext.Current.CancellationToken);
        }
        catch
        {
            await app.DisposeAsync();
            throw;
        }

        return app;
    }

    private static async Task<HttpStatusCode> StatusAsync(WebApplication app, string path)
    {
        using var response = await app.GetTestClient().GetAsync(path, TestContext.Current.CancellationToken);

        return response.StatusCode;
    }

    private static async Task<JsonNode> DocumentAsync(WebApplication app) =>
        JsonNode.Parse(await app.GetTestClient().GetStringAsync("/openapi/v1.json", TestContext.Current.CancellationToken))!;

    private static string[] Statuses(JsonNode document, string path) =>
        [.. document["paths"]![path]!["get"]!["responses"]!.AsObject().Select(response => response.Key).Order()];

    private sealed class OnlyControllers(Type[] controllers) : IApplicationFeatureProvider<ControllerFeature>
    {
        public void PopulateFeature(IEnumerable<ApplicationPart> parts, ControllerFeature feature)
        {
            feature.Controllers.Clear();
            foreach (var controller in controllers) feature.Controllers.Add(controller.GetTypeInfo());
        }
    }

    [ApiController]
    public sealed class AliasController : ControllerBase
    {
        [HttpGet("/alias/{id:int}")]
        [FaultStatus<LookupFault>(nameof(LookupFault.Gone), StatusCodes.Status410Gone)]
        public Results<Ok<int>, FaultProblem<LookupFault>> Get(int id) => Find(id).ToHttpResult();
    }

    [ApiController]
    public sealed class AliasBesideItsTargetController : ControllerBase
    {
        [HttpGet("/beside/{id:int}")]
        [FaultStatus<LookupFault>(nameof(LookupFault.Missing), StatusCodes.Status410Gone)]
        [FaultStatus<LookupFault>(nameof(LookupFault.Gone), StatusCodes.Status410Gone)]
        public Results<Ok<int>, FaultProblem<LookupFault>> Get(int id) => Find(id).ToHttpResult();
    }

    [ApiController]
    public sealed class TargetController : ControllerBase
    {
        [HttpGet("/target/{id:int}")]
        [FaultStatus<LookupFault>(nameof(LookupFault.Missing), StatusCodes.Status410Gone)]
        public Results<Ok<int>, FaultProblem<LookupFault>> Get(int id) => Find(id).ToHttpResult();
    }

    [ApiController]
    public sealed class AliasWithAnotherStatusController : ControllerBase
    {
        [HttpGet("/two/{id:int}")]
        [FaultStatus<LookupFault>(nameof(LookupFault.Missing), StatusCodes.Status410Gone)]
        [FaultStatus<LookupFault>(nameof(LookupFault.Gone), StatusCodes.Status409Conflict)]
        public Results<Ok<int>, FaultProblem<LookupFault>> Get(int id) => Find(id).ToHttpResult();
    }

    [ApiController]
    public sealed class TargetWithTwoStatusesController : ControllerBase
    {
        [HttpGet("/twice/{id:int}")]
        [FaultStatus<LookupFault>(nameof(LookupFault.Missing), StatusCodes.Status410Gone)]
        [FaultStatus<LookupFault>(nameof(LookupFault.Missing), StatusCodes.Status409Conflict)]
        public Results<Ok<int>, FaultProblem<LookupFault>> Get(int id) => Find(id).ToHttpResult();
    }

    [ApiController]
    public sealed class WithoutAliasController : ControllerBase
    {
        [HttpGet("/without/{id:int}")]
        [WithoutFaults<LookupFault>(nameof(LookupFault.Gone))]
        public Results<Ok<int>, FaultProblem<LookupFault>> Get(int id) => Find(id).ToHttpResult();
    }

    [ApiController]
    public sealed class PlainLookupController : ControllerBase
    {
        [HttpGet("/plain/{id:int}")]
        public Results<Ok<int>, FaultProblem<LookupFault>> Get(int id) => Find(id).ToHttpResult();
    }

    [ApiController]
    public sealed class MisnamedLookupController : ControllerBase
    {
        [HttpGet("/misnamed/{id:int}")]
        [FaultStatus<LookupFault>("Vanished", StatusCodes.Status410Gone)]
        public Results<Ok<int>, FaultProblem<LookupFault>> Get(int id) => Find(id).ToHttpResult();
    }
}
