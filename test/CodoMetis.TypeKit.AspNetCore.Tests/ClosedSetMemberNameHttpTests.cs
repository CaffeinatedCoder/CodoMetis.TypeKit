using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using CodoMetis.TypeKit.Generators.Probes;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.OpenApi;

namespace CodoMetis.TypeKit.AspNetCore.Tests;

/// <summary>
/// A closed set whose members declare their names with <c>[MemberName]</c> (issue 185), over HTTP: the
/// document's enum, a route, a query and a header value, a body, a response, a fault and a refused value all
/// carry the declared name, and the field's own is refused as any unknown name is.
/// </summary>
public sealed class ClosedSetMemberNameHttpTests
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public sealed record Parcel(ProbeNamed Status, ProbeParcel.Status? Leg);

    private static readonly string[] Names = ["Open", "in-progress", "shipped", "order.Cancelled", ProbeNamed.Awkward.Name, "1", "class", "returned"];

    public static TheoryData<OpenApiSpecVersion> Versions => [.. OpenApiVersions.V3];

    private static Result<Parcel, ProbeNamedFault> Find(int id) => id switch
    {
        1 => new Parcel(ProbeNamed.InProgress, ProbeParcel.Status.Sent),
        2 => Result.Error(ProbeNamedFault.NameTaken),
        3 => Result.Error(ProbeNamedFault.Locked),
        _ => Result.Error(ProbeNamedFault.NotFound),
    };

    private static Task<ProbeHost> StartAsync(OpenApiSpecVersion version = OpenApiVersions.Default) =>
        ProbeHost.StartAsync(openApi => openApi.AddTypeKit(), version: version,
            services: services =>
            {
                services.AddProblemDetails();
                services.AddFaultResponses();
            },
            endpoints: app =>
            {
                app.MapGet("/named/{status}", string (ProbeNamed status) => status.Match(open: () => "open", inProgress: () => "inProgress", shipped: () => "shipped", cancelled: () => "cancelled", awkward: () => "awkward", one: () => "one", @default: () => "default", sentBack: () => "sentBack"));
                app.MapGet("/named", string (ProbeNamed status, [Microsoft.AspNetCore.Mvc.FromHeader(Name = "X-Leg")] ProbeParcel.Status? leg) => status.Name + "|" + leg?.Name);
                app.MapPost("/named", Parcel (Parcel parcel) => parcel);
                app.MapGet("/parcels/{id:int}", (int id) => Find(id).ToHttpResult());
                app.MapGet("/held/{held}", string (ProbeNamedHolder held) => held.Value.Name).WithValueObjectFaults();
            });

    [Theory]
    [MemberData(nameof(Versions))]
    public async Task The_document_s_enum_lists_the_declared_names(OpenApiSpecVersion version)
    {
        await using var app = await StartAsync(version);
        var document = await app.DocumentAsync();

        Enum(document.Resolve(document.Property(nameof(Parcel), "status"))).ShouldBe(Names);
        Enum(document.Resolve(document.Parameter("/named/{status}", "get", "status"))).ShouldBe(Names);
        Enum(document.Resolve(document.Parameter("/named", "get", "status"))).ShouldBe(Names);
        Enum(document.Resolve(document.Parameter("/named", "get", "X-Leg"))).ShouldBe(["sent", "lost"]);
    }

    private static IEnumerable<string?> Enum(JsonNode schema) =>
        schema["enum"].ShouldNotBeNull($"no enum: {schema.ToJsonString()}").AsArray().Where(node => node is not null).Select(node => node!.GetValue<string>());

    /// <summary>
    /// Every member by its declared name, percent-encoded as a client sends it, in the query string and in the
    /// route. A name that holds a slash is the exception in the route: ASP.NET Core leaves an encoded slash
    /// encoded in a route value (KB-093), so that name does not arrive and is refused as an unknown one.
    /// </summary>
    [Fact]
    public async Task A_route_and_a_query_value_bind_by_the_declared_name()
    {
        await using var app = await StartAsync();
        string[] parameters = ["open", "inProgress", "shipped", "cancelled", "awkward", "one", "default", "sentBack"];

        foreach (var (member, parameter) in ProbeNamed.All.Zip(parameters))
        {
            (await app.Client.GetStringAsync($"/named?status={Uri.EscapeDataString(member.Name)}", Cancel)).ShouldBe(member.Name + "|", member.Name);

            var routed = await app.Client.GetAsync($"/named/{Uri.EscapeDataString(member.Name)}", Cancel);

            if (member.Name.Contains('/'))
            {
                routed.StatusCode.ShouldBe(HttpStatusCode.BadRequest, member.Name);
                continue;
            }

            routed.StatusCode.ShouldBe(HttpStatusCode.OK, member.Name);
            (await routed.Content.ReadAsStringAsync(Cancel)).ShouldBe(parameter, member.Name);
        }

        using var request = new HttpRequestMessage(HttpMethod.Get, "/named?status=shipped") { Headers = { { "X-Leg", "lost" } } };
        (await (await app.Client.SendAsync(request, Cancel)).Content.ReadAsStringAsync(Cancel)).ShouldBe("shipped|lost");
    }

    [Theory]
    [InlineData("/named/InProgress")]
    [InlineData("/named/In-Progress")]
    [InlineData("/named?status=InProgress")]
    [InlineData("/named?status=Shipped")]
    public async Task The_field_s_name_is_refused_as_any_unknown_name_is(string path)
    {
        await using var app = await StartAsync();

        (await app.Client.GetAsync(path, Cancel)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task A_body_and_a_response_carry_the_declared_name()
    {
        await using var app = await StartAsync();

        var response = await app.Client.PostAsync("/named", new StringContent("""{"status":"in-progress","leg":"lost"}""", System.Text.Encoding.UTF8, "application/json"), Cancel);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync(Cancel)).ShouldBe("""{"status":"in-progress","leg":"lost"}""");

        (await app.Client.PostAsync("/named", new StringContent("""{"status":"InProgress","leg":null}""", System.Text.Encoding.UTF8, "application/json"), Cancel))
            .StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    /// <summary>What a client matches a problem on is the declared name, so the field can be renamed; a member without one keeps its field's.</summary>
    [Theory]
    [InlineData(9, HttpStatusCode.NotFound, "order.not-found")]
    [InlineData(2, HttpStatusCode.Conflict, "order.name-taken")]
    [InlineData(3, HttpStatusCode.Forbidden, "Locked")]
    public async Task A_fault_s_problem_names_it_by_the_declared_name(int id, HttpStatusCode status, string name)
    {
        await using var app = await StartAsync();

        var response = await app.Client.GetAsync($"/parcels/{id}", Cancel);

        response.StatusCode.ShouldBe(status);
        (await response.Content.ReadFromJsonAsync<JsonNode>(Cancel))!["fault"]!.GetValue<string>().ShouldBe(name);
    }

    [Fact]
    public async Task A_success_beside_the_faults_writes_the_declared_names()
    {
        await using var app = await StartAsync();

        (await app.Client.GetStringAsync("/parcels/1", Cancel)).ShouldBe("""{"status":"in-progress","leg":"sent"}""");
    }

    /// <summary>A value object over the set binds by the set's declared name, and its refusal is explained as any value object's.</summary>
    [Fact]
    public async Task A_value_object_over_the_set_binds_by_the_declared_name()
    {
        await using var app = await StartAsync();

        (await app.Client.GetStringAsync("/held/in-progress", Cancel)).ShouldBe("in-progress");

        var refused = await app.Client.GetAsync("/held/InProgress", Cancel);
        refused.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await refused.Content.ReadFromJsonAsync<JsonNode>(Cancel))!["errors"]!["held"]!.AsArray().Single()!.GetValue<string>().ShouldBe("Unreadable");
    }
}
