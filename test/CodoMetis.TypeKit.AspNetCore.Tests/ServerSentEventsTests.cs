using System.Collections.Concurrent;
using System.Net.ServerSentEvents;
using CodoMetis.TypeKit.Generators.Probes;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.OpenApi;

namespace CodoMetis.TypeKit.AspNetCore.Tests;

/// <summary>
/// A server-sent events response whose payload is a value object, a closed set or a shape of them is described as the
/// same response over the wrapped type, with value objects as components and inlined.
/// </summary>
/// <remarks>
/// <para>
/// ASP.NET Core 11 describes <c>TypedResults.ServerSentEvents</c> over <c>SseItem&lt;T&gt;</c> with one event's shape:
/// an object of <c>data</c>, <c>event</c> and <c>id</c> under <c>text/event-stream</c>, as OpenAPI 3.2's
/// <c>itemSchema</c>, and as the extension <c>x-oai-itemSchema</c> in a 3.1 or 3.0 document (KB-073). The payload,
/// <c>data</c>, is an ordinary schema of <c>T</c>, so the schema transformers reach it: a value object's is its
/// component, which holds the wrapped type's schema, and the object around it is ASP.NET's. ASP.NET Core 10 describes
/// the same endpoint by the <c>SseItem&lt;T&gt;</c> type itself, a component whose <c>data</c> is that same schema.
/// </para>
/// <para>
/// Each value-object endpoint sits beside its control over the wrapped type, and the two are compared with every
/// reference followed (issue 214, check 5).
/// </para>
/// </remarks>
public sealed class ServerSentEventsTests
{
    public sealed record ControlEvent(Guid Id, int Count, DayOfWeek Day, Guid[] Related);

    // Named apart from the probes, so that its own component is told from a value object's in the inlined rows; and no
    // XML comment, which ASP.NET would publish as the component's description, where the control has none.
    public sealed record StreamedEvent(ProbeId Id, ProbeCount Count, ProbeWeekday Day, ProbeId[] Related);

    private static async IAsyncEnumerable<SseItem<T>> Events<T>(T payload)
    {
        yield return new SseItem<T>(payload);
        await Task.CompletedTask;
    }

    private static void Stream<T>(WebApplication app, string path, T payload) => app.MapGet(path, () => TypedResults.ServerSentEvents(Events(payload)));

    private static readonly Guid Id = Guid.Parse("0199a3f4-1c00-7000-8000-000000000001");

    /// <summary>
    /// The payloads whose control is a reference type or a nullable. ASP.NET Core 10 describes the stream by the
    /// <c>SseItem&lt;T&gt;</c> component, whose <c>data</c> then admits null where a struct value object's does not:
    /// the difference of a nullable position, which <c>NullablePositionTests</c> holds, and no matter of the stream.
    /// ASP.NET Core 11 builds the event's <c>data</c> from <c>T</c> with no null, so there every payload is a row.
    /// </summary>
    private static readonly string[] NullableOnAspNetCore10 = ["string", "a validated string", "a record class over a string", "a nullable int"];

    /// <summary>Each payload as a value object and as what it wraps: one per wrapped family a stream is likely to carry, a nullable, a list and a shape.</summary>
    private static readonly Dictionary<string, Action<WebApplication, string, string>> Payloads = new()
    {
        ["Guid"] = (app, probe, control) => { Stream(app, probe, ProbeId.From(Id)); Stream(app, control, Id); },
        ["int"] = (app, probe, control) => { Stream(app, probe, ProbeCount.From(1)); Stream(app, control, 1); },
        ["decimal"] = (app, probe, control) => { Stream(app, probe, ProbeAmount.From(1.5m)); Stream(app, control, 1.5m); },
        ["string"] = (app, probe, control) => { Stream(app, probe, ProbeName.From("a")); Stream(app, control, "a"); },
        ["DateTimeOffset"] = (app, probe, control) => { Stream(app, probe, ProbeMoment.From(DateTimeOffset.UnixEpoch)); Stream(app, control, DateTimeOffset.UnixEpoch); },
        ["enum"] = (app, probe, control) => { Stream(app, probe, ProbeWeekday.From(DayOfWeek.Monday)); Stream(app, control, DayOfWeek.Monday); },
        ["a validated string"] = (app, probe, control) => { Stream(app, probe, ProbeCode.FromKnownGood("ABC")); Stream(app, control, "ABC"); },
        ["a record class over a string"] = (app, probe, control) => { Stream(app, probe, ProbeLabel.From("a")); Stream(app, control, "a"); },
        ["a nullable int"] = (app, probe, control) => { Stream<ProbeCount?>(app, probe, ProbeCount.From(1)); Stream<int?>(app, control, 1); },
        ["a list of Guid"] = (app, probe, control) => { Stream(app, probe, new List<ProbeId> { ProbeId.From(Id) }); Stream(app, control, new List<Guid> { Id }); },
        ["a shape of them"] = (app, probe, control) =>
        {
            Stream(app, probe, new StreamedEvent(ProbeId.From(Id), ProbeCount.From(1), ProbeWeekday.From(DayOfWeek.Monday), [ProbeId.From(Id)]));
            Stream(app, control, new ControlEvent(Id, 1, DayOfWeek.Monday, [Id]));
        },
    };

    private static string Path(string payload, bool probe) => $"/sse/{(probe ? "probe" : "control")}/{payload.Replace(' ', '-')}";

    private static readonly ConcurrentDictionary<(OpenApiSpecVersion, bool), Task<OpenApiJson>> Documents = new();

    private static Task<OpenApiJson> DocumentAsync(OpenApiSpecVersion version, bool inline) =>
        Documents.GetOrAdd((version, inline), static key => ProbeHost.DocumentAsync(
            openApi => openApi.AddTypeKit(typeKit => typeKit.InlineValueObjects = key.Item2),
            version: key.Item1,
            endpoints: app =>
            {
                foreach (var (payload, map) in Payloads) map(app, Path(payload, probe: true), Path(payload, probe: false));
                Stream(app, "/sse/set", ProbeStatus.Open);
            }));

    public static TheoryData<string, OpenApiSpecVersion, bool> Cells()
    {
        var data = new TheoryData<string, OpenApiSpecVersion, bool>();
#if NET11_0_OR_GREATER
        var payloads = Payloads.Keys;
#else
        var payloads = Payloads.Keys.Except(NullableOnAspNetCore10);
#endif
        foreach (var payload in payloads)
        foreach (var version in OpenApiVersions.V3)
        foreach (var inline in new[] { false, true })
            data.Add(payload, version, inline);

        return data;
    }

    [Theory]
    [MemberData(nameof(Cells))]
    public async Task An_event_s_payload_is_described_as_the_wrapped_type_s_and_the_event_around_it_is_ASP_NET_s(string payload, OpenApiSpecVersion version, bool inline)
    {
        var document = await DocumentAsync(version, inline);
        var probe = Event(document, Path(payload, probe: true), version);
        var control = Event(document, Path(payload, probe: false), version);

        var data = probe["properties"]!["data"].ShouldNotBeNull();
        document.Expand(data)!.ShouldDescribeTheSameAs(document.Expand(control["properties"]!["data"])!, $"{payload}, the payload");
        if (inline) data.ToJsonString().ShouldNotContain("Probe", customMessage: $"'{payload}' refers to a value object's component: {data.ToJsonString()}");

        Without(probe, "data").ShouldDescribeTheSameAs(Without(control, "data"), $"{payload}, the event around the payload");
    }

    public static TheoryData<OpenApiSpecVersion, bool> VersionsAndReferences => new(OpenApiVersions.V3.SelectMany(version => new[] { (version, false), (version, true) }));

    [Theory]
    [MemberData(nameof(VersionsAndReferences))]
    public async Task A_closed_set_as_the_payload_is_the_string_enum_of_its_members(OpenApiSpecVersion version, bool inline)
    {
        var document = await DocumentAsync(version, inline);

        document.Resolve(Event(document, "/sse/set", version)["properties"]!["data"]!)
                .ShouldDescribeTheSameAs(JsonNode.Parse("""{"enum":["Open","Shipped","Cancelled"],"type":"string"}""")!);
    }

    /// <summary>Where ASP.NET writes the event's schema, per target and version: the control of the theory above, which reads it from there.</summary>
    [Theory]
    [MemberData(nameof(Versions))]
    public async Task The_event_s_schema_is_where_ASP_NET_writes_it_for_the_version(OpenApiSpecVersion version)
    {
        var document = await DocumentAsync(version, inline: false);
        var media = document.Root["paths"]![Path("Guid", probe: false)]!["get"]!["responses"]!["200"]!["content"]!["text/event-stream"]!.AsObject();

#if NET11_0_OR_GREATER
        media.Select(keyword => keyword.Key).ShouldBe([version >= OpenApiSpecVersion.OpenApi3_2 ? "itemSchema" : "x-oai-itemSchema"]);
        Event(document, Path("Guid", probe: false), version).ToJsonString()
            .ShouldBe("""{"required":["data"],"type":"object","properties":{"data":{"type":"string","format":"uuid"},"event":{"type":"string"},"id":{"type":"string"}}}""");
#else
        media.ToJsonString().ShouldBe("""{"schema":{"$ref":"#/components/schemas/SseItemOfGuid"}}""");
#endif
    }

    public static TheoryData<OpenApiSpecVersion> Versions => [.. OpenApiVersions.V3];

    /// <summary>One event's schema: OpenAPI 3.2's <c>itemSchema</c>, its extension below 3.2, and on ASP.NET Core 10 the component of <c>SseItem&lt;T&gt;</c>.</summary>
    private static JsonNode Event(OpenApiJson document, string path, OpenApiSpecVersion version)
    {
        var media = document.Root["paths"]![path]!["get"]!["responses"]!["200"]!["content"]!["text/event-stream"]!;

        return document.Resolve(media["itemSchema"] ?? media["x-oai-itemSchema"] ?? media["schema"] ?? throw new InvalidOperationException($"{path}, {version}: no schema of an event in {media.ToJsonString()}"));
    }

    private static JsonNode Without(JsonNode @event, string property)
    {
        var copy = @event.DeepClone();
        copy["properties"]!.AsObject().Remove(property);
        return copy;
    }
}
