using System.ComponentModel;
using System.Globalization;
using System.Text;
using System.Text.Json;
using CodoMetis.TypeKit.Generators.Probes;
using CodoMetis.TypeKit.ValueObjects;

namespace CodoMetis.TypeKit.Generators.Tests;

/// <summary>
/// A value object over <see cref="double"/>, <see cref="float"/> or <see cref="Half"/> formats <c>"X"</c> and
/// <c>"x"</c> as its wrapped type does, on each target, and its <c>Parse</c> rejects the hex text as the wrapped
/// type's default styles do, without quoting it (issue 319).
/// </summary>
/// <remarks>
/// On .NET 11 the three write an IEEE 754 hexadecimal float under <c>"X"</c>, <c>0X1.8P+0</c> for 1.5, with the
/// culture's decimal separator; on .NET 10 the format throws <see cref="FormatException"/> (KB-083). The generated
/// <c>ToString</c> and both <c>TryFormat</c>s call the wrapped type's own, so each row answers what the wrapped type
/// answers on the runtime it runs on, the exception included, with a null provider as the invariant culture, through
/// <c>ToString</c>, the UTF-16 <c>TryFormat</c> and the UTF-8 one alike.
/// </remarks>
public sealed class HexFloatFormatTests
{
    private static readonly CultureInfo Comma = CultureInfo.GetCultureInfo("de-DE");

    private static readonly string?[] Formats = ["X", "x", "X4", "x0", "X17"];

    public static TheoryData<string> Types => [.. Sweeps.Keys];

    private static readonly IReadOnlyDictionary<string, Func<IReadOnlyList<string>>> Sweeps = new Dictionary<string, Func<IReadOnlyList<string>>>
    {
        ["double"]               = () => Disagreements<ProbeRatio, double>([0, -0.0, 1.5, -0.1, double.MaxValue, double.Epsilon, double.NaN, double.NegativeInfinity]),
        ["float"]                = () => Disagreements<ParityFloat, float>([0, 1.5f, -0.1f, float.MaxValue, float.Epsilon, float.NaN, float.PositiveInfinity]),
        ["Half"]                 = () => Disagreements<ParityHalf, Half>([Half.Zero, (Half)1.5, (Half)(-0.1), Half.MaxValue, Half.Epsilon, Half.NaN, Half.NegativeInfinity]),
        ["double, record class"] = () => Disagreements<DoubleAmountClass, double>([1.5, -0.1, double.NaN]),
    };

    [Theory]
    [MemberData(nameof(Types))]
    public void X_formats_as_the_wrapped_type_does(string type)
    {
        // Under a comma culture, so a null provider that meant the current culture would show.
        var previous = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = Comma;
        IReadOnlyList<string> disagreements;

        try
        {
            disagreements = Sweeps[type]();
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }

        disagreements.ShouldBeEmpty($"{disagreements.Count} rows of {type} disagree:{Environment.NewLine}{string.Join(Environment.NewLine, disagreements.Take(25))}");
    }

    /// <summary>What the Generators README states per target.</summary>
    [Fact]
    public void X_is_a_hex_float_on_NET_11_and_refused_on_NET_10()
    {
        var ratio = ProbeRatio.From(1.5);
#if NET11_0_OR_GREATER
        ratio.ToString("X", null).ShouldBe("0X1.8P+0");
        ratio.ToString("x", Comma).ShouldBe("0x1,8p+0");
        ParityHalf.From((Half)1.5).ToString("X", null).ShouldBe("0X1.8P+0");
#else
        Should.Throw<FormatException>(() => ratio.ToString("X", null));
        Should.Throw<FormatException>(() => ParityHalf.From((Half)1.5).ToString("X", null));
#endif
    }

    public static TheoryData<string> HexTexts => ["0X1.8P+0", "0x1.8p0", "0X1,8P+0", "-0x1.999999999999ap-4", "1.8p0"];

    /// <summary>
    /// The default styles read no hex float, on either target, so neither does a value object's <c>Parse</c>: it
    /// rejects the text with the message that names the value object and the wrapped type, and quotes nothing.
    /// </summary>
    [Theory]
    [MemberData(nameof(HexTexts))]
    public void Parse_rejects_a_hex_float_as_the_wrapped_type_does_and_quotes_nothing(string text)
    {
        double.TryParse(text, CultureInfo.InvariantCulture, out _).ShouldBeFalse(text);
        float.TryParse(text, CultureInfo.InvariantCulture, out _).ShouldBeFalse(text);
        Half.TryParse(text, CultureInfo.InvariantCulture, out _).ShouldBeFalse(text);

        Rejected("ProbeRatio", "Double", () => ProbeRatio.Parse(text, null), text);
        Rejected("ProbeRatio", "Double", () => ProbeRatio.Parse(text.AsSpan(), null), text);
        Rejected("ProbeRatio", "Double", () => ProbeRatio.Parse(Encoding.UTF8.GetBytes(text), null), text);
        Rejected("ProbeRatio", "Double", () => TypeDescriptor.GetConverter(typeof(ProbeRatio)).ConvertFromInvariantString(text), text);
        Rejected("ParityFloat", "Single", () => ParityFloat.Parse(text, Comma), text);
        Rejected("ParityHalf", "Half", () => ParityHalf.Parse(text, CultureInfo.InvariantCulture), text);

        ProbeRatio.TryParse(text, null, out _).ShouldBeFalse(text);
        ParityFloat.TryParse(text.AsSpan(), null, out _).ShouldBeFalse(text);
        ParityHalf.TryParse(Encoding.UTF8.GetBytes(text), null, out _).ShouldBeFalse(text);
    }

    /// <summary>
    /// .NET 11's <c>INumberBase&lt;TSelf&gt;.TryParsePartial</c> is not generated: a value object's members are the same
    /// on every target (decision 145).
    /// </summary>
    [Fact]
    public void A_value_object_offers_no_TryParsePartial()
    {
        foreach (var type in new[] { typeof(ProbeRatio), typeof(ParityFloat), typeof(ParityHalf), typeof(DoubleAmountClass) })
            type.GetMethods().Where(method => method.Name == "TryParsePartial").ShouldBeEmpty(type.Name);
    }

    /// <summary>The floor: a sweep that compared nothing would pass everything.</summary>
    [Fact]
    public void The_sweep_covers_the_three_types_and_both_record_shapes() => Sweeps.Count.ShouldBe(4);

    private static void Rejected(string valueObject, string wrapped, Func<object?> parse, string text)
    {
        var rejection = Should.Throw<FormatException>(parse, text);

        rejection.Message.ShouldStartWith($"{valueObject} could not read the input as {wrapped}.");
        rejection.Message.ShouldNotContain(text);
        rejection.InnerException.ShouldBeNull();
    }

    private static IReadOnlyList<string> Disagreements<TSelf, T>(T[] values)
        where TSelf : IPlainValueObject<TSelf, T>, IValueObject<TSelf, T>, IUtf8SpanFormattable, ISpanFormattable
        where T : notnull, ISpanFormattable, IUtf8SpanFormattable
    {
        List<string> found = [];
        var invariant = CultureInfo.InvariantCulture;
        var rows      = 0;

        void Compare(string what, Func<object?> wrapped, Func<object?> unwrapped)
        {
            rows++;
            var expected = Outcome(unwrapped);
            var actual   = Outcome(wrapped);

            if (expected != actual) found.Add($"{typeof(TSelf).Name}: {what}: the wrapped type gives {expected}, the value object {actual}");
        }

        foreach (var raw in values)
        {
            var valueObject = TSelf.From(raw);

            foreach (var format in Formats)
            foreach (var provider in new IFormatProvider?[] { null, invariant, Comma })
            {
                var given = provider ?? invariant;
                var cell  = $"{raw.ToString(null, invariant)} as \"{format}\" in {(provider is null ? "null" : ((CultureInfo)provider).Name.Length == 0 ? "invariant" : ((CultureInfo)provider).Name)}";

                Compare($"ToString {cell}", () => valueObject.ToString(format, provider), () => raw.ToString(format, given));
                Compare($"UTF-16 TryFormat {cell}", () => Utf16(valueObject, format, provider, 64), () => Utf16(raw, format, given, 64));
                Compare($"UTF-8 TryFormat {cell}", () => Utf8(valueObject, format, provider, 64), () => Utf8(raw, format, given, 64));
                Compare($"UTF-16 TryFormat into 4 chars {cell}", () => Utf16(valueObject, format, provider, 4), () => Utf16(raw, format, given, 4));
                Compare($"UTF-8 TryFormat into 4 bytes {cell}", () => Utf8(valueObject, format, provider, 4), () => Utf8(raw, format, given, 4));
            }
        }

        rows.ShouldBe(values.Length * Formats.Length * 3 * 5, typeof(TSelf).Name);
        return found;
    }

    private static string Utf16<T>(T value, string? format, IFormatProvider? provider, int size) where T : ISpanFormattable
    {
        Span<char> destination = stackalloc char[size];
        return value.TryFormat(destination, out var written, format, provider) ? destination[..written].ToString() : "false";
    }

    private static string Utf8<T>(T value, string? format, IFormatProvider? provider, int size) where T : IUtf8SpanFormattable
    {
        Span<byte> destination = stackalloc byte[size];
        return value.TryFormat(destination, out var written, format, provider) ? Encoding.UTF8.GetString(destination[..written]) : "false";
    }

    /// <summary>The answer, or the type of the exception thrown instead.</summary>
    private static string Outcome(Func<object?> answer)
    {
        try
        {
            return answer()?.ToString() ?? "null";
        }
        catch (Exception exception)
        {
            return $"!{exception.GetType().Name}";
        }
    }
}
