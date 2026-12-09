using Serilog;
using Serilog.Core;
using Serilog.Events;

namespace CodoMetis.TypeKit.Facts;

/// <summary>
/// design/knowledge/KB-096: Serilog cuts a destructured string longer than <c>ToMaximumStringLength(n)</c> to its first
/// <c>n - 1</c> characters and <c>…</c>, and leaves a string it does not destructure whole. A destructuring policy's
/// result is taken as it is: a <see cref="ScalarValue"/> the policy builds is never cut, while a value it hands back to
/// the factory Serilog passes in, as <c>Destructure.ByTransforming</c> does, is cut, and at <c>ToMaximumDepth</c> is
/// null. A list keeps <c>ToMaximumCollectionCount</c> items before any policy sees one.
/// </summary>
public sealed class KB096
{
    private const string Long = "0123456789";

    private sealed record Box(string Text);

    private sealed record Holder(Box Box, string Name);

    /// <summary>A policy that builds its own scalar, as one that does not hand its text back.</summary>
    private sealed class OwnScalar : IDestructuringPolicy
    {
        public bool TryDestructure(object value, ILogEventPropertyValueFactory propertyValueFactory, out LogEventPropertyValue result)
        {
            result = value is Box box ? new ScalarValue(box.Text) : null!;
            return result is not null;
        }
    }

    [Fact]
    public void A_destructured_string_is_cut_to_n_minus_one_characters_and_an_ellipsis()
    {
        Capture(c => c.Destructure.ToMaximumStringLength(5), "{@Text}", Long).ShouldBe("\"0123\u2026\"");
        Capture(c => c.Destructure.ToMaximumStringLength(10), "{@Text}", Long).ShouldBe("\"0123456789\"");
        Capture(c => c.Destructure.ToMaximumStringLength(2), "{@Text}", Long).ShouldBe("\"0\u2026\"");
        Capture(c => c.Destructure.ToMaximumStringLength(5), "{@Holder}", new Holder(new Box("x"), Long)).ShouldContain("Name: \"0123\u2026\"");
    }

    [Fact]
    public void A_string_that_is_not_destructured_is_not_cut() =>
        Capture(c => c.Destructure.ToMaximumStringLength(5), "{Text}", Long).ShouldBe("\"0123456789\"");

    [Fact]
    public void A_scalar_a_policy_builds_is_not_cut_and_one_handed_back_to_the_factory_is()
    {
        Capture(c => c.Destructure.ToMaximumStringLength(5).Destructure.With(new OwnScalar()), "{@Box}", new Box(Long)).ShouldBe("\"0123456789\"");
        Capture(c => c.Destructure.ToMaximumStringLength(5).Destructure.ByTransforming<Box>(box => box.Text), "{@Box}", new Box(Long)).ShouldBe("\"0123\u2026\"");
    }

    /// <summary>
    /// The policy is asked at the depth of the value; the factory answers null when that depth is the maximum, as it
    /// does for every value beneath an object at the maximum. A string at that depth is captured.
    /// </summary>
    [Fact]
    public void A_value_handed_back_to_the_factory_at_the_maximum_depth_is_null()
    {
        var holder = new Holder(new Box(Long), Long);

        Capture(c => c.Destructure.ToMaximumDepth(2).Destructure.ByTransforming<Box>(box => box.Text), "{@Holder}", holder)
            .ShouldBe("Holder { Box: null, Name: \"0123456789\" }");
        Capture(c => c.Destructure.ToMaximumDepth(2).Destructure.With(new OwnScalar()), "{@Holder}", holder)
            .ShouldBe("Holder { Box: \"0123456789\", Name: \"0123456789\" }");
        Capture(c => c.Destructure.ToMaximumDepth(3).Destructure.ByTransforming<Box>(box => box.Text), "{@Holder}", holder)
            .ShouldBe("Holder { Box: \"0123456789\", Name: \"0123456789\" }");
    }

    [Fact]
    public void A_list_keeps_the_maximum_count_of_items_whatever_a_policy_answers() =>
        Capture(c => c.Destructure.ToMaximumCollectionCount(2).Destructure.ByTransforming<Box>(box => box.Text), "{@List}", new[] { new Box("a"), new Box("b"), new Box("c") })
            .ShouldBe("[\"a\", \"b\"]");

    private static string Capture(Func<LoggerConfiguration, LoggerConfiguration> configure, string template, object value)
    {
        var events = new List<LogEvent>();

        using (var logger = configure(new LoggerConfiguration().WriteTo.Sink(new ListSink(events))).CreateLogger())
            logger.Information(template, value);

        return events.ShouldHaveSingleItem().Properties.Single().Value.ToString();
    }

    private sealed class ListSink(List<LogEvent> events) : ILogEventSink
    {
        public void Emit(LogEvent logEvent) => events.Add(logEvent);
    }
}
