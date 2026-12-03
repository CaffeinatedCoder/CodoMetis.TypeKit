using System.Reflection;
using CodoMetis.TypeKit.CompilerServices;
using CodoMetis.TypeKit.Generators.Probes;

namespace CodoMetis.TypeKit.Generators.Tests;

/// <summary>
/// Every value object the generators give a <c>Parse</c> carries <see cref="GeneratedParsableAttribute"/>, and what
/// it answers from the <see cref="Type"/> alone is what the value object's own <c>TryParse</c> and <c>Parse</c> say:
/// whether the text is read, and for a refusal the fault <c>Create</c> answered (issue 260).
/// </summary>
/// <remarks>
/// The types are every value object of the probes, so each parsing strategy is a row without being listed: a wrapped
/// type with <c>TryParse</c>, one that parses through its type converter, a static <c>Parse</c>, a string
/// constructor, an enum. A strategy added later is a row the day a probe has it.
/// </remarks>
public sealed class GeneratedParsableAttributeTests
{
    private const string Secret = "http://[SECRET-7f3a";

    private static readonly string[] Texts =
    [
        "", " ", "0", "5", "100", "101", "-1", "1.5", "abc", "ABC", " ABC ", "ab", "Monday", "true", Secret,
        "0199aaaa-0000-7000-8000-000000000000", "2026-12-03", "2026-12-03T10:00:00Z", "10:00:00", "ABC-123", "9783161484100",
    ];

    private static IEnumerable<Type> ValueObjects =>
        typeof(ProbeCode).Assembly.GetTypes().Where(type =>
            type.GetCustomAttribute<GeneratedValueObjectAttribute>(inherit: false) is { } generated && generated.ValueObjectType == type);

    private static bool Parses(Type type) =>
        type.GetInterfaces().Any(candidate => candidate.IsGenericType && candidate.GetGenericTypeDefinition() == typeof(IParsable<>) && candidate.GenericTypeArguments[0] == type);

    public static TheoryData<Type> Parsable => [.. ValueObjects.Where(Parses)];

    [Fact]
    public void A_value_object_carries_it_exactly_where_it_parses()
    {
        ValueObjects.Count(Parses).ShouldBeGreaterThan(20, "the probes parse by every strategy");

        foreach (var type in ValueObjects)
        {
            var entry = type.GetCustomAttribute<GeneratedParsableAttribute>(inherit: false);

            (entry is not null).ShouldBe(Parses(type), type.FullName);
            entry?.ValueObjectType.ShouldBe(type);
        }
    }

    [Theory]
    [MemberData(nameof(Parsable))]
    public void It_answers_as_the_value_object_s_own_parsing_does(Type type)
    {
        var entry = type.GetCustomAttribute<GeneratedParsableAttribute>(inherit: false)!;
        var own = (IOwnParsing)Activator.CreateInstance(typeof(OwnParsing<>).MakeGenericType(type))!;

        foreach (var text in Texts)
        {
            var reads = entry.Reads(text, provider: null, out var fault, out var faultText);

            reads.ShouldBe(own.TryParse(text), $"{type.Name} over '{text}'");

            var refusal = own.Refusal(text);

            if (reads)
            {
                refusal.ShouldBeNull($"{type.Name} over '{text}'");
                fault.ShouldBeNull();
                faultText.ShouldBeNull();
            }
            else if (fault is null)
            {
                faultText.ShouldBeNull();
                refusal.ShouldNotBeNull().ShouldStartWith($"{type.Name} could not read the input as ", customMessage: $"{type.Name} over '{text}'");
            }
            else
            {
                faultText.ShouldBe(fault.ToString());
                refusal.ShouldNotBeNull().ShouldStartWith($"{type.Name} refused the input ({faultText}).", customMessage: $"{type.Name} over '{text}'");
            }
        }
    }

    [Fact]
    public void A_refusal_hands_over_the_fault_Create_answered()
    {
        Entry<ProbeCode>().Reads("abc", null, out var fault, out var text).ShouldBeFalse();
        fault.ShouldBe(ProbeCodeFault.NotUpperCase);
        text.ShouldBe(nameof(ProbeCodeFault.NotUpperCase));

        Entry<ProbeCode>().Reads("ab", null, out fault, out _).ShouldBeFalse();
        fault.ShouldBe(ProbeCodeFault.TooShort);

        Entry<ProbePercentage>().Reads("101", null, out fault, out text).ShouldBeFalse();
        fault.ShouldBe(ProbePercentageFault.OutOfRange);
        text.ShouldBe(nameof(ProbePercentageFault.OutOfRange));

        Entry<ProbePercentage>().Reads("100", null, out fault, out text).ShouldBeTrue();
        fault.ShouldBeNull();
        text.ShouldBeNull();
    }

    /// <summary>Text the wrapped type cannot read has no fault, and nothing is thrown that could carry it.</summary>
    [Theory]
    [MemberData(nameof(Parsable))]
    public void Unreadable_text_is_no_fault_and_no_exception(Type type)
    {
        // A wrapped type that reads any text reads this one too: a string, a Uri-like text type.
        if (type.GetCustomAttribute<GeneratedParsableAttribute>(inherit: false)!.Reads(Secret, null, out var fault, out var faultText)) return;

        if (fault is not null) faultText.ShouldNotBeNull().ShouldNotContain("SECRET");
    }

    /// <summary>Binding parses with the invariant culture, and so does a null provider here.</summary>
    [Fact]
    public void A_null_provider_is_the_invariant_culture()
    {
        var previous = System.Globalization.CultureInfo.CurrentCulture;
        System.Globalization.CultureInfo.CurrentCulture = new("de-DE");

        try
        {
            Entry<ProbeAmount>().Reads("1.5", null, out _, out _).ShouldBeTrue();
            ProbeAmount.Parse("1.5", System.Globalization.CultureInfo.InvariantCulture).Value.ShouldBe(1.5m);
            Entry<ProbeAmount>().Reads("1,5", new System.Globalization.CultureInfo("de-DE"), out _, out _).ShouldBeTrue();
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentCulture = previous;
        }
    }

    private static GeneratedParsableAttribute Entry<T>() => typeof(T).GetCustomAttribute<GeneratedParsableAttribute>(inherit: false)!;

    private interface IOwnParsing
    {
        bool TryParse(string text);

        /// <summary>The message of the <see cref="FormatException"/> the value object's <c>Parse</c> throws, or null where it reads the text.</summary>
        string? Refusal(string text);
    }

    private sealed class OwnParsing<T> : IOwnParsing where T : IParsable<T>
    {
        public bool TryParse(string text) => T.TryParse(text, System.Globalization.CultureInfo.InvariantCulture, out _);

        public string? Refusal(string text)
        {
            try
            {
                T.Parse(text, System.Globalization.CultureInfo.InvariantCulture);
                return null;
            }
            catch (FormatException refusal)
            {
                return refusal.Message;
            }
        }
    }
}
