#if NET11_0_OR_GREATER
using System.Net;
using System.Text;
using CodoMetis.TypeKit.Generators.Probes;
using CodoMetis.TypeKit.ValueObjects;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace CodoMetis.TypeKit.AspNetCore.Tests.Net11;

// A value object over a string beside a flag: no number case, so ASP.NET Core's reading of numbers from strings shares no token.
public union NameOrFlag(ProbeName, bool);

/// <summary>
/// A minimal API reads a union over a value object from a request body once the HTTP JSON options hold
/// <see cref="ValueObjectUnionClassifier"/> (issue 322), as it reads the same union over the wrapped types. Under
/// ASP.NET Core's defaults a number is read from a string too, so beside a number case a string is ambiguous for
/// every union, the control included.
/// </summary>
public sealed class UnionRequestTests
{
    private static async Task<(HttpStatusCode Status, string Body)> PostAsync(string path, string json, bool classifier)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        if (classifier) builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.TypeClassifiers.Add(new ValueObjectUnionClassifier()));

        await using var app = builder.Build();
        app.MapPost("/ids", ([FromBody] IdOrCount id) => id.Value switch
        {
            ProbeId probe => $"id {probe.Value}",
            int count => $"count {count}",
            _ => "no case",
        });
        app.MapPost("/guids", ([FromBody] GuidOrCount id) => id.Value switch
        {
            Guid guid => $"id {guid}",
            int count => $"count {count}",
            _ => "no case",
        });
        app.MapPost("/names", ([FromBody] NameOrFlag name) => name.Value switch
        {
            ProbeName probe => $"name {probe.Value}",
            bool flag => $"flag {flag}",
            _ => "no case",
        });
        await app.StartAsync(TestContext.Current.CancellationToken);

        using var response = await app.GetTestClient().PostAsync(path, new StringContent(json, Encoding.UTF8, "application/json"), TestContext.Current.CancellationToken);
        return (response.StatusCode, await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    private const string Id = "\"0199a3f4-1c00-7000-8000-000000000001\"";

    [Fact]
    public async Task With_the_classifier_in_the_http_options_each_case_is_bound()
    {
        (await PostAsync("/names", "true", classifier: true)).ShouldBe((HttpStatusCode.OK, "flag True"));
        (await PostAsync("/names", "\"Ab c\"", classifier: true)).ShouldBe((HttpStatusCode.OK, "name Ab c"));
        (await PostAsync("/ids", "5", classifier: true)).ShouldBe((HttpStatusCode.OK, "count 5"));
    }

    /// <summary>ASP.NET Core reads a number from a string, so the string is the number's token too: a 400 for the union as for its control.</summary>
    [Fact]
    public async Task A_string_beside_a_number_is_refused_as_for_the_union_over_the_wrapped_types()
    {
        (await PostAsync("/guids", "5", classifier: true)).ShouldBe((HttpStatusCode.OK, "count 5"), "the control");
        (await PostAsync("/guids", Id, classifier: true)).Status.ShouldBe(HttpStatusCode.BadRequest, "the control");
        (await PostAsync("/ids", Id, classifier: true)).Status.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Without_it_the_other_case_s_token_is_a_bad_request()
    {
        (await PostAsync("/names", "true", classifier: false)).Status.ShouldBe(HttpStatusCode.BadRequest);
        (await PostAsync("/ids", "5", classifier: false)).Status.ShouldBe(HttpStatusCode.BadRequest);
        (await PostAsync("/names", "\"Ab c\"", classifier: false)).ShouldBe((HttpStatusCode.OK, "name Ab c"));
    }
}
#endif
