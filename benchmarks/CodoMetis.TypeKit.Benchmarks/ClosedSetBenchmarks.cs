using System.Text.Json;
using System.Text.Json.Serialization;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Configs;
using CodoMetis.TypeKit.ClosedSets;

namespace CodoMetis.TypeKit.Benchmarks;

/// <summary>
/// A closed set read from JSON, as a value and as a dictionary key, by its generated converter, called
/// directly so that only the converter is measured. The token is the last member, which the converter
/// reaches after comparing every other name: the worst case of a set of three and of thirty-two.
/// </summary>
[MemoryDiagnoser]
[CategoriesColumn]
[GroupBenchmarksBy(BenchmarkLogicalGroupRule.ByCategory)]
public class ClosedSetBenchmarks
{
    private static readonly JsonSerializerOptions Options = new();

    private static readonly JsonConverter<SmallStatus> Small = (JsonConverter<SmallStatus>)Options.GetConverter(typeof(SmallStatus));
    private static readonly JsonConverter<LargeStatus> Large = (JsonConverter<LargeStatus>)Options.GetConverter(typeof(LargeStatus));

    private static readonly byte[] SmallValue = "\"Cancelled\""u8.ToArray();
    private static readonly byte[] LargeValue = "\"Archived\""u8.ToArray();
    private static readonly byte[] SmallKey   = """{"Cancelled":1}"""u8.ToArray();
    private static readonly byte[] LargeKey   = """{"Archived":1}"""u8.ToArray();

    [Benchmark, BenchmarkCategory("Value")]
    public SmallStatus SmallSetValue()
    {
        var reader = new Utf8JsonReader(SmallValue);
        reader.Read();
        return Small.Read(ref reader, typeof(SmallStatus), Options)!;
    }

    [Benchmark, BenchmarkCategory("Value")]
    public LargeStatus LargeSetValue()
    {
        var reader = new Utf8JsonReader(LargeValue);
        reader.Read();
        return Large.Read(ref reader, typeof(LargeStatus), Options)!;
    }

    [Benchmark, BenchmarkCategory("Key")]
    public SmallStatus SmallSetKey()
    {
        var reader = new Utf8JsonReader(SmallKey);
        reader.Read();
        reader.Read();
        return Small.ReadAsPropertyName(ref reader, typeof(SmallStatus), Options);
    }

    [Benchmark, BenchmarkCategory("Key")]
    public LargeStatus LargeSetKey()
    {
        var reader = new Utf8JsonReader(LargeKey);
        reader.Read();
        reader.Read();
        return Large.ReadAsPropertyName(ref reader, typeof(LargeStatus), Options);
    }
}

public sealed partial class SmallStatus : IClosedSet<SmallStatus>
{
    public static readonly SmallStatus Open = new();
    public static readonly SmallStatus Shipped = new();
    public static readonly SmallStatus Cancelled = new();
}

public sealed partial class LargeStatus : IClosedSet<LargeStatus>
{
    public static readonly LargeStatus Draft = new();
    public static readonly LargeStatus Submitted = new();
    public static readonly LargeStatus Received = new();
    public static readonly LargeStatus Queued = new();
    public static readonly LargeStatus Assigned = new();
    public static readonly LargeStatus Accepted = new();
    public static readonly LargeStatus Rejected = new();
    public static readonly LargeStatus Planned = new();
    public static readonly LargeStatus Scheduled = new();
    public static readonly LargeStatus Started = new();
    public static readonly LargeStatus Paused = new();
    public static readonly LargeStatus Resumed = new();
    public static readonly LargeStatus Blocked = new();
    public static readonly LargeStatus Unblocked = new();
    public static readonly LargeStatus Reviewed = new();
    public static readonly LargeStatus Approved = new();
    public static readonly LargeStatus Declined = new();
    public static readonly LargeStatus Escalated = new();
    public static readonly LargeStatus Delegated = new();
    public static readonly LargeStatus Picked = new();
    public static readonly LargeStatus Packed = new();
    public static readonly LargeStatus Weighed = new();
    public static readonly LargeStatus Labelled = new();
    public static readonly LargeStatus Shipped = new();
    public static readonly LargeStatus InTransit = new();
    public static readonly LargeStatus Delayed = new();
    public static readonly LargeStatus Rerouted = new();
    public static readonly LargeStatus Delivered = new();
    public static readonly LargeStatus Returned = new();
    public static readonly LargeStatus Refunded = new();
    public static readonly LargeStatus Closed = new();
    public static readonly LargeStatus Archived = new();
}
