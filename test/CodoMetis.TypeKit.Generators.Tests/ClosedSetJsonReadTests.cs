using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using CodoMetis.TypeKit.ClosedSets;
using CodoMetis.TypeKit.CompilerServices;
using CodoMetis.TypeKit.Generators.Probes;

namespace CodoMetis.TypeKit.Generators.Tests;

/// <summary>
/// A closed set read from JSON by its generated converter, as a value and as a dictionary key: the
/// token is compared with each member's name as UTF-8 bytes on the reader, and no string is made of it
/// (#396). <c>GetString()</c> allocated one per token, 40 bytes for <c>Cancelled</c>.
/// </summary>
/// <remarks>
/// The converter is called directly, so only it is measured. These run against a Debug build of the
/// probes, as <see cref="AllocationAndNumberHandlingTests"/> do.
/// </remarks>
public sealed class ClosedSetJsonReadTests
{
    private const int Calls = 100;

    private static readonly Dictionary<string, Action<JsonSerializerOptions>> Sets = new()
    {
        ["plain"] = EveryMemberIsReadWithoutAllocating<ProbeStatus>,
        ["declared names"] = EveryMemberIsReadWithoutAllocating<ProbeNamed>,
        ["declared names, nested"] = EveryMemberIsReadWithoutAllocating<ProbeParcel.Status>,
        ["two files"] = EveryMemberIsReadWithoutAllocating<ProbeSplit>,
        ["nested"] = EveryMemberIsReadWithoutAllocating<ProbeShipment.Status>,
        ["keywords"] = EveryMemberIsReadWithoutAllocating<ProbeKeyword>,
        ["escaped keywords"] = EveryMemberIsReadWithoutAllocating<ProbeEscaped>,
        ["members with data"] = EveryMemberIsReadWithoutAllocating<ProbeTier>,
        ["a fault set"] = EveryMemberIsReadWithoutAllocating<ProbeOrderFault>,
    };

    private static readonly Dictionary<string, Func<JsonSerializerOptions>> Options = new()
    {
        ["the defaults"] = () => new JsonSerializerOptions(),
        ["a relaxed encoder"] = () => new JsonSerializerOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping },
    };

    public static TheoryData<string, string> Cells =>
    [
        .. from set in Sets.Keys
           from options in Options.Keys
           select (set, options)
    ];

    /// <summary>
    /// Every member of every shape of set, written as the serializer writes it under the options (the
    /// default encoder escapes <c>ProbeNamed.Awkward</c>'s quotes, non-ASCII and <c>&amp;</c>) and as a
    /// token whose every character is escaped: read back as itself, allocating nothing.
    /// </summary>
    [Theory]
    [MemberData(nameof(Cells))]
    public void Every_member_is_read_without_allocating(string set, string options) =>
        Sets[set](Options[options]());

    private static void EveryMemberIsReadWithoutAllocating<TSet>(JsonSerializerOptions options)
        where TSet : class, IClosedSet<TSet>
    {
        var converter = (JsonConverter<TSet>)options.GetConverter(typeof(TSet));

        foreach (var member in TSet.All)
        {
            var name = member.Name;
            foreach (var value in new[] { JsonSerializer.SerializeToUtf8Bytes(name, options), Escaped(name) })
            {
                var key = Encoding.UTF8.GetBytes("{" + Encoding.UTF8.GetString(value) + ":1}");

                ReferenceEquals(ReadValue(converter, value, options), member).ShouldBeTrue(name);
                ReferenceEquals(ReadKey(converter, key, options), member).ShouldBeTrue(name);

                Allocated(() => ReadValue(converter, value, options)).ShouldBe(0, $"{name} as a value, {Encoding.UTF8.GetString(value)}");
                Allocated(() => ReadKey(converter, key, options)).ShouldBe(0, $"{name} as a key, {Encoding.UTF8.GetString(key)}");
            }
        }
    }

    /// <summary>
    /// A token that is no member's name is refused naming the set and not the input, as before: one in
    /// another case, one a member's name with a character more or less, one that matches a member's
    /// name only once unescaped wrongly, and a JSON value that is no string.
    /// </summary>
    [Theory]
    [InlineData("\"cancelled\"")]
    [InlineData("\"Cancelle\"")]
    [InlineData("\"Cancelledd\"")]
    [InlineData("\"\"")]
    [InlineData("\"Can\\\\celled\"")]
    [InlineData("\"in\\u002Dprogress\\u0000\"")]
    [InlineData("3")]
    [InlineData("true")]
    [InlineData("[]")]
    public void A_token_that_is_no_member_s_name_is_refused_without_quoting_it(string json)
    {
        var refusalMessage = GeneratedClosedSets.NoMemberInJson(nameof(ProbeNamed)).Message;
        var options = new JsonSerializerOptions();
        var utf8 = Encoding.UTF8.GetBytes(json);

        var value = Should.Throw<JsonException>(() => ReadValue((JsonConverter<ProbeNamed>)options.GetConverter(typeof(ProbeNamed)), utf8, options));
        value.Message.ShouldBe(refusalMessage);

        if (!json.StartsWith('"')) return;

        var key = Encoding.UTF8.GetBytes("{" + json + ":1}");
        var refusal = Should.Throw<JsonException>(() => ReadKey((JsonConverter<ProbeNamed>)options.GetConverter(typeof(ProbeNamed)), key, options));
        refusal.Message.ShouldBe(refusalMessage);
    }

    /// <summary>Through the serializer as well: the escaped form of a declared name reads as its member.</summary>
    [Fact]
    public void An_escaped_token_reads_through_the_serializer()
    {
        JsonSerializer.Deserialize<ProbeNamed>("\"in\\u002Dprogress\"").ShouldBeSameAs(ProbeNamed.InProgress);
        JsonSerializer.Deserialize<Dictionary<ProbeNamed, int>>("{\"\\u0072eturned\":1}")!.Keys.Single().ShouldBeSameAs(ProbeNamed.SentBack);
    }

    /// <summary>
    /// A name that is a lone surrogate has no UTF-8 form, so it is compared as a string and the set still
    /// compiles; its other members are compared as UTF-8 and read without allocating. The serializer
    /// cannot write such a name, and reads the escaped surrogate as no member, as it did before.
    /// </summary>
    [Fact]
    public void A_name_with_no_UTF_8_form_compiles_and_leaves_the_other_members_as_they_are()
    {
        var options = new JsonSerializerOptions();
        var converter = (JsonConverter<ProbeUnpaired>)options.GetConverter(typeof(ProbeUnpaired));
        var paired = "\"Paired\""u8.ToArray();

        ProbeUnpaired.Unpaired.Name.ShouldBe("\ud800");
        ProbeUnpaired.Parse("\ud800").ShouldBeSameAs(ProbeUnpaired.Unpaired);
        ReadValue(converter, paired, options).ShouldBeSameAs(ProbeUnpaired.Paired);
        Allocated(() => ReadValue(converter, paired, options)).ShouldBe(0);

        Should.Throw<Exception>(() => JsonSerializer.Deserialize<ProbeUnpaired>("\"\\ud800\"")).ShouldBeOfType<JsonException>();
    }

    /// <summary>
    /// A token split across the segments of a sequence, which a reader over a pipe or a stream can see,
    /// is compared as a whole: split at every byte, as a value and as a key.
    /// </summary>
    [Fact]
    public void A_token_split_across_segments_reads_as_its_member()
    {
        var options = new JsonSerializerOptions();
        var converter = (JsonConverter<ProbeNamed>)options.GetConverter(typeof(ProbeNamed));
        var value = "\"in\\u002Dprogress\""u8.ToArray();
        var key = "{\"in\\u002Dprogress\":1}"u8.ToArray();

        for (var at = 1; at < value.Length; at++)
        {
            var reader = new Utf8JsonReader(Split(value, at));
            reader.Read();
            converter.Read(ref reader, typeof(ProbeNamed), options).ShouldBeSameAs(ProbeNamed.InProgress, $"split at {at}");
        }

        for (var at = 1; at < key.Length; at++)
        {
            var reader = new Utf8JsonReader(Split(key, at));
            reader.Read();
            reader.Read();
            converter.ReadAsPropertyName(ref reader, typeof(ProbeNamed), options).ShouldBeSameAs(ProbeNamed.InProgress, $"split at {at}");
        }
    }

    private static System.Buffers.ReadOnlySequence<byte> Split(byte[] json, int at)
    {
        var first = new Segment(json.AsMemory(0, at), 0);
        var last = first.Append(json.AsMemory(at));
        return new System.Buffers.ReadOnlySequence<byte>(first, 0, last, last.Memory.Length);
    }

    private sealed class Segment : System.Buffers.ReadOnlySequenceSegment<byte>
    {
        public Segment(ReadOnlyMemory<byte> memory, long runningIndex)
        {
            Memory = memory;
            RunningIndex = runningIndex;
        }

        public Segment Append(ReadOnlyMemory<byte> memory)
        {
            var next = new Segment(memory, RunningIndex + Memory.Length);
            Next = next;
            return next;
        }
    }

    private static TSet? ReadValue<TSet>(JsonConverter<TSet> converter, byte[] json, JsonSerializerOptions options)
    {
        var reader = new Utf8JsonReader(json);
        reader.Read();
        return converter.Read(ref reader, typeof(TSet), options);
    }

    private static TSet ReadKey<TSet>(JsonConverter<TSet> converter, byte[] json, JsonSerializerOptions options)
    {
        var reader = new Utf8JsonReader(json);
        reader.Read();
        reader.Read();
        return converter.ReadAsPropertyName(ref reader, typeof(TSet), options);
    }

    /// <summary>The name as a JSON string with every UTF-16 code unit written as its escape.</summary>
    private static byte[] Escaped(string name)
    {
        var json = new StringBuilder("\"");
        foreach (var c in name) json.Append('\\').Append('u').Append(((int)c).ToString("X4"));
        return Encoding.UTF8.GetBytes(json.Append('"').ToString());
    }

    private static long Allocated(Action action)
    {
        // Twice first: type loading, static initialisation and the JSON contract caches allocate once.
        action();
        action();

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < Calls; i++) action();
        return GC.GetAllocatedBytesForCurrentThread() - before;
    }
}
