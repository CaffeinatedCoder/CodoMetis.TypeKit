using CodoMetis.TypeKit.Generators.Probes;
using Serilog;
using Serilog.Core;
using Serilog.Events;

namespace CodoMetis.TypeKit.Serilog.Tests;

/// <summary>
/// With <c>Destructure.WithTypeKit()</c>, a value object is logged as what it prints wherever Serilog
/// destructures it, so a masked one stays masked (spikes/SensitiveValues, findings 4 and 5).
/// </summary>
public sealed class DestructuringTests
{
    private const string Secret = "hunter2-secret";

    private static readonly ProbeSecret Masked = ProbeSecret.From(Secret);
    private static readonly ProbePin Pin = ProbePin.From(271828);
    private static readonly ProbeId Id = ProbeId.From(Guid.Parse("0199aaaa-bbbb-7ccc-8ddd-eeeeeeeeeeee"));
    private static readonly ProbeCount Count = ProbeCount.From(3);

    public sealed record Holder(ProbeSecret Secret, ProbePin Pin, ProbeId Id, string Name);

    public sealed record Plain(string Name, int Age);

    [Fact]
    public void Without_it_a_destructured_value_object_shows_what_it_masks()
    {
        // Why the package exists: Serilog reads the public Value, past the ToString() that masks it.
        Render(configure: null, "{@Secret}", Masked).ShouldContain(Secret);
    }

    [Fact]
    public void A_masked_value_object_is_logged_as_its_mask_when_destructured()
    {
        Render("{@Secret}", Masked).ShouldBe("\"***\"");
        Render("{@Pin}", Pin).ShouldBe("\"****\"");
    }

    [Fact]
    public void Inside_a_destructured_record_list_or_dictionary_it_stays_masked()
    {
        var holder = Render("{@Holder}", new Holder(Masked, Pin, Id, "Ann"));
        holder.ShouldBe("Holder { Secret: \"***\", Pin: \"****\", Id: \"0199aaaa-bbbb-7ccc-8ddd-eeeeeeeeeeee\", Name: \"Ann\" }");

        Render("{@List}", new List<ProbeSecret> { Masked, Masked }).ShouldBe("[\"***\", \"***\"]");
        Render("{@Map}", new Dictionary<string, ProbeSecret> { ["a"] = Masked }).ShouldBe("[(\"a\": \"***\")]");
    }

    [Fact]
    public void Any_other_value_object_is_logged_as_its_text_not_as_its_Value_property()
    {
        Render("{@Id}", Id).ShouldBe("\"0199aaaa-bbbb-7ccc-8ddd-eeeeeeeeeeee\"");
        Render("{@Count}", Count).ShouldBe("\"3\"");
    }

    [Fact]
    public void A_nullable_value_object_is_destructured_as_the_value_object()
    {
        ProbeSecret? none = null;
        ProbeCount? count = Count;

        Render("{@Count}", count).ShouldBe("\"3\"");
        Render("{@None}", none).ShouldBe("null");
    }

    [Fact]
    public void Scalars_and_other_types_are_left_to_Serilog()
    {
        Render("{Secret}", Masked).ShouldBe("\"***\"");
        Render("{@Plain}", new Plain("Ann", 42)).ShouldBe("Plain { Name: \"Ann\", Age: 42 }");
    }

    public sealed record Order(ProbeStatus Status, ProbeTier Tier);

    /// <summary>
    /// A closed set is logged as what it prints, its name, as Microsoft.Extensions.Logging logs it.
    /// Destructured by its properties, it was <c>{ Rank: 2, Perk: "…", Name: …, QualifiedName: … }</c>:
    /// its constant data reached the log through a path the set never chose.
    /// </summary>
    [Fact]
    public void A_closed_set_is_logged_as_its_name_when_destructured()
    {
        Render("{@Tier}", ProbeTier.Premium).ShouldBe("\"Premium\"");
        Render("{@Order}", new Order(ProbeStatus.Shipped, ProbeTier.Basic)).ShouldBe("Order { Status: \"Shipped\", Tier: \"Basic\" }");
        Render("{@List}", new List<ProbeStatus> { ProbeStatus.Open, ProbeStatus.Cancelled }).ShouldBe("[\"Open\", \"Cancelled\"]");
    }

    /// <summary>A hand-written <c>ToString()</c> is the set's seam, and what it prints is what is logged.</summary>
    [Fact]
    public void A_closed_set_with_its_own_ToString_is_logged_as_what_it_prints() =>
        Render("{@Level}", ProbeLabelled.High).ShouldBe("\"high priority\"");

    /// <summary>
    /// An instance that is no member has no name, and its <c>ToString()</c> throws. Serilog catches it
    /// and says so in the event: the log shows the defect rather than a null, and the call still logs.
    /// </summary>
    [Fact]
    public void An_instance_that_is_no_member_is_logged_as_the_failure_to_capture_it() =>
        Render("{@Level}", ProbeLevel.Unlisted()).ShouldBe("\"Capturing the property value threw an exception: InvalidOperationException\"");

    [Fact]
    public void Without_it_a_destructured_closed_set_shows_its_data() =>
        Render(configure: null, "{@Tier}", ProbeTier.Premium).ShouldContain("Priority support.");

    /// <summary>
    /// The policy is asked about every type Serilog destructures and remembers its answer. Held in a static
    /// dictionary, each type lived as long as the process: a type of a collectible assembly, a plugin's, was never
    /// unloaded once it had been logged (issue 364). The control beside it shows the type is collected where
    /// Serilog alone destructures it, so the policy is what the first row judges.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_type_of_a_collectible_assembly_is_unloaded_after_it_was_destructured(bool withTypeKit)
    {
        var type = LogACollectibleType(withTypeKit);

        for (var attempt = 0; attempt < 20 && type.IsAlive; attempt++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }

        type.IsAlive.ShouldBeFalse(withTypeKit ? "the policy keeps the type it was asked about" : "Serilog alone keeps the type");
    }

    /// <summary>In a method of its own, never inlined, so no local of the test keeps the type or its instance.</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static WeakReference LogACollectibleType(bool withTypeKit)
    {
        var assembly = System.Reflection.Emit.AssemblyBuilder.DefineDynamicAssembly(new System.Reflection.AssemblyName($"Collectible{Guid.NewGuid():N}"), System.Reflection.Emit.AssemblyBuilderAccess.RunAndCollect);
        var builder = assembly.DefineDynamicModule("main").DefineType("Plugin.Dto", System.Reflection.TypeAttributes.Public | System.Reflection.TypeAttributes.Class);
        builder.DefineField("Name", typeof(string), System.Reflection.FieldAttributes.Public);
        var type = builder.CreateType();

        var events = new List<LogEvent>();
        var configuration = new LoggerConfiguration().WriteTo.Sink(new ListSink(events));
        if (withTypeKit) configuration = configuration.Destructure.WithTypeKit();

        using (var logger = configuration.CreateLogger())
            logger.Information("{@Dto}", Activator.CreateInstance(type));

        events.ShouldHaveSingleItem();
        events.Clear();

        return new WeakReference(type);
    }

    /// <summary>
    /// One value object or closed set per wrapped-type kind, each with the text it prints. Serilog cuts a destructured
    /// string to <c>Destructure.ToMaximumStringLength</c>; the text of each must be cut the same way, or a long value
    /// object reaches every sink whole, past the limit the application set (issue 399).
    /// </summary>
    public static TheoryData<string, object> Printed() => new()
    {
        { "string", ProbeName.From("a fairly long customer name") },
        { "string, record class", ProbeLabel.From("a label of some length") },
        { "string, masked", Masked },
        { "int, masked", Pin },
        { "Guid", Id },
        { "int", ProbeCount.From(-1234567890) },
        { "decimal", ProbeAmount.From(12345.6789m) },
        { "double", ProbeRatio.From(0.123456789) },
        { "bool", ProbeFlag.From(false) },
        { "DateTime", ProbeTimestamp.From(new DateTime(2026, 12, 9, 10, 11, 12, DateTimeKind.Utc)) },
        { "DateOnly", ProbeDate.From(new DateOnly(2026, 12, 9)) },
        { "DateTimeOffset", ProbeMoment.From(new DateTimeOffset(2026, 12, 9, 10, 11, 12, TimeSpan.FromHours(1))) },
        { "TimeOnly", ProbeTime.From(new TimeOnly(10, 11, 12)) },
        { "TimeSpan", ProbeDuration.From(TimeSpan.FromMinutes(1234.5)) },
        { "NodaTime", ProbeInstant.From(NodaTime.Instant.FromUtc(2026, 12, 9, 10, 11)) },
        { "Uri", ProbeUri.From(new Uri("https://example.com/a/rather/long/path")) },
        { "enum", ProbeWeekday.From(DayOfWeek.Wednesday) },
        { "own wrapped type", ProbeSku.From(ProbeSkuText.Parse("SKU-123")) },
        { "validated", ProbeCode.FromKnownGood("ORDER-CODE") },
        { "closed set", ProbeStatus.Cancelled },
        { "closed set, own ToString", ProbeLabelled.High },
        { "closed set, [MemberName]", ProbeNamed.Awkward },
        { "closed set as the wrapped type", ProbeNamedHolder.From(ProbeNamed.Cancelled) },
    };

    /// <summary>
    /// Shorter than, equal to and longer than the text, and Serilog's least limit: each must log as the same text logged
    /// as a string, which Serilog cuts to its first <c>n - 1</c> characters and <c>…</c>.
    /// </summary>
    [Theory]
    [MemberData(nameof(Printed))]
    public void The_maximum_string_length_cuts_its_text_as_it_cuts_a_string(string kind, object value)
    {
        var text = value.ToString()!;

        foreach (var limit in new[] { 2, text.Length - 1, text.Length, text.Length + 1 }.Where(limit => limit >= 2).Distinct())
        {
            Func<global::Serilog.Configuration.LoggerDestructuringConfiguration, LoggerConfiguration> configure =
                destructure => destructure.ToMaximumStringLength(limit).Destructure.WithTypeKit();
            var expected = limit < text.Length ? text[..(limit - 1)] + "\u2026" : text;

            Render(configure, "{@Value}", value).ShouldBe(Render(configure, "{@Value}", text), $"{kind}, limit {limit}");
            ((ScalarValue)Capture(configure, "{@Value}", value)).Value.ShouldBe(expected, $"{kind}, limit {limit}");
        }
    }

    /// <summary>Inside a record, a list and a dictionary the text is cut too: those paths reach the policy through Serilog's own.</summary>
    [Fact]
    public void The_maximum_string_length_cuts_it_inside_a_record_list_or_dictionary()
    {
        Func<global::Serilog.Configuration.LoggerDestructuringConfiguration, LoggerConfiguration> configure =
            destructure => destructure.ToMaximumStringLength(5).Destructure.WithTypeKit();

        Render(configure, "{@Holder}", new Holder(Masked, Pin, Id, "Ann")).ShouldBe("Holder { Secret: \"***\", Pin: \"****\", Id: \"0199\u2026\", Name: \"Ann\" }");
        Render(configure, "{@List}", new List<ProbeId> { Id }).ShouldBe("[\"0199\u2026\"]");
        Render(configure, "{@Map}", new Dictionary<string, ProbeStatus> { ["a"] = ProbeStatus.Cancelled }).ShouldBe("[(\"a\": \"Canc\u2026\")]");
    }

    /// <summary>
    /// The other two limits, as Serilog applies them to <c>Destructure.ByTransforming</c>: a list of value objects keeps
    /// <c>ToMaximumCollectionCount</c> items, and a value object at <c>ToMaximumDepth</c> is captured as null, as its
    /// <c>Value</c> is without the package, while one above it is its text.
    /// </summary>
    [Fact]
    public void The_maximum_collection_count_and_depth_apply_as_they_do_to_a_transformed_type()
    {
        Render(destructure => destructure.ToMaximumCollectionCount(1).Destructure.WithTypeKit(), "{@List}", new List<ProbeId> { Id, Id })
            .ShouldBe("[\"0199aaaa-bbbb-7ccc-8ddd-eeeeeeeeeeee\"]");

        var holder = new Holder(Masked, Pin, Id, "Ann");
        Render(destructure => destructure.ToMaximumDepth(2).Destructure.WithTypeKit(), "{@Holder}", holder)
            .ShouldBe("Holder { Secret: null, Pin: null, Id: null, Name: \"Ann\" }");
        Render(destructure => destructure.ToMaximumDepth(3).Destructure.WithTypeKit(), "{@Holder}", holder)
            .ShouldBe("Holder { Secret: \"***\", Pin: \"****\", Id: \"0199aaaa-bbbb-7ccc-8ddd-eeeeeeeeeeee\", Name: \"Ann\" }");
        Render(destructure => destructure.ToMaximumDepth(2).Destructure.ByTransforming<ProbeId>(id => id.ToString()), "{@Holder}", holder)
            .ShouldContain("Id: null");
    }

    private static string Render(string template, object? value) =>
        Render(configure: destructure => destructure.WithTypeKit(), template, value);

    private static string Render(Func<global::Serilog.Configuration.LoggerDestructuringConfiguration, LoggerConfiguration>? configure, string template, object? value)
    {
        var events = new List<LogEvent>();
        var configuration = new LoggerConfiguration().WriteTo.Sink(new ListSink(events));
        if (configure is not null) configuration = configure(configuration.Destructure);

        using (var logger = configuration.CreateLogger())
            logger.Information(template, value);

        return events.ShouldHaveSingleItem().Properties.Single().Value.ToString();
    }

    private static LogEventPropertyValue Capture(Func<global::Serilog.Configuration.LoggerDestructuringConfiguration, LoggerConfiguration> configure, string template, object? value)
    {
        var events = new List<LogEvent>();

        using (var logger = configure(new LoggerConfiguration().WriteTo.Sink(new ListSink(events)).Destructure).CreateLogger())
            logger.Information(template, value);

        return events.ShouldHaveSingleItem().Properties.Single().Value;
    }

    private sealed class ListSink(List<LogEvent> events) : ILogEventSink
    {
        public void Emit(LogEvent logEvent) => events.Add(logEvent);
    }
}
