#if NET11_0_OR_GREATER
using System.ComponentModel;
using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.Json;
using CodoMetis.TypeKit.ValueObjects;

namespace CodoMetis.TypeKit.Generators.Tests.Net11;

/// <summary>
/// A value object over a number type .NET 11 adds (<see cref="Decimal32"/>, <see cref="Decimal64"/>,
/// <see cref="Decimal128"/>, <see cref="BFloat16"/>) gets the surface the wrapped type supports, and every member of
/// it answers what the wrapped type answers (issue 212). The JSON is <c>JsonParityTests</c>', and the arithmetic
/// <c>ArithmeticParityTests</c>'.
/// </summary>
/// <remarks>
/// The generators read the wrapped type's interfaces, so nothing here is new in the generators: these rows hold that
/// the interfaces .NET 11 gives the four types are the ones the generated members call, and that each answers as the
/// wrapped type does, under the invariant culture where the provider is null, as for every other wrapped type.
/// </remarks>
public sealed class Net11NumberTypeTests
{
    private static readonly CultureInfo Comma = CultureInfo.GetCultureInfo("de-DE");

    /// <summary>Formats each type supports, and some it refuses: the two refuse alike.</summary>
    private static readonly string?[] Formats = [null, "", "G", "G3", "E2", "e4", "F2", "N1", "P0", "C", "R", "X", "D", "Q"];

    /// <summary>Texts that read as a number, in one culture or the other, and texts that do not.</summary>
    private static readonly string[] Texts =
    [
        "1.50", "-0", "0.0010", "1,5", "1,234.5", "1.234,5", "  7 ", "1e3", "-1.5E-3", "NaN", "Infinity", "-Infinity", "\u221E",
        "1.5e400", "79228162514264337593543950336", "0x10", "1_000", "", " ", "abc", "1.2.3",
    ];

    public static TheoryData<string> Types => [.. Sweeps.Keys];

    private static readonly IReadOnlyDictionary<string, Func<IReadOnlyList<string>>> Sweeps = new Dictionary<string, Func<IReadOnlyList<string>>>
    {
        ["Decimal32"]  = () => Disagreements<Decimal32Amount, Decimal32>([Decimal32.Zero, Decimal32.NegativeZero, Decimal32.One, Decimal32.Parse("1.50", CultureInfo.InvariantCulture), Decimal32.Parse("-1234.5", CultureInfo.InvariantCulture), Decimal32.MinValue, Decimal32.MaxValue, Decimal32.Epsilon, Decimal32.NaN, Decimal32.PositiveInfinity]),
        ["Decimal64"]  = () => Disagreements<Decimal64Amount, Decimal64>([Decimal64.Zero, Decimal64.NegativeZero, Decimal64.One, Decimal64.Parse("1.50", CultureInfo.InvariantCulture), Decimal64.Parse("-1234.5", CultureInfo.InvariantCulture), Decimal64.MinValue, Decimal64.MaxValue, Decimal64.Epsilon, Decimal64.NaN, Decimal64.NegativeInfinity]),
        ["Decimal128"] = () => Disagreements<Decimal128Amount, Decimal128>([Decimal128.Zero, Decimal128.NegativeZero, Decimal128.One, Decimal128.Parse("1.50", CultureInfo.InvariantCulture), Decimal128.Parse("79228162514264337593543950335.25", CultureInfo.InvariantCulture), Decimal128.MinValue, Decimal128.MaxValue, Decimal128.Epsilon, Decimal128.NaN, Decimal128.PositiveInfinity]),
        ["BFloat16"]   = () => Disagreements<BFloat16Amount, BFloat16>([BFloat16.Zero, BFloat16.NegativeZero, BFloat16.One, BFloat16.Parse("1.5", CultureInfo.InvariantCulture), BFloat16.Parse("-1234.5", CultureInfo.InvariantCulture), BFloat16.MinValue, BFloat16.MaxValue, BFloat16.Epsilon, BFloat16.NaN, BFloat16.NegativeInfinity]),
        ["Decimal128, without arithmetic"] = () => Disagreements<Decimal128Price, Decimal128>([Decimal128.Zero, Decimal128.Parse("1.50", CultureInfo.InvariantCulture), Decimal128.NaN]),
        ["Decimal64, record class"]        = () => Disagreements<Decimal64AmountClass, Decimal64>([Decimal64.Zero, Decimal64.Parse("1.50", CultureInfo.InvariantCulture), Decimal64.NaN]),
        ["BFloat16, record class"]         = () => Disagreements<BFloat16AmountClass, BFloat16>([BFloat16.Zero, BFloat16.Parse("1.5", CultureInfo.InvariantCulture), BFloat16.NaN]),
    };

    [Theory]
    [MemberData(nameof(Types))]
    public void Every_generated_member_answers_as_the_wrapped_type(string type)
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

    [Fact]
    public void Each_gets_the_interfaces_its_wrapped_type_supports()
    {
        foreach (var type in new[] { typeof(Decimal32Amount), typeof(Decimal64Amount), typeof(Decimal128Amount), typeof(BFloat16Amount), typeof(Decimal128Price), typeof(Decimal128Quote) })
        {
            var interfaces = type.GetInterfaces().Where(i => i.IsGenericType).Select(i => i.GetGenericTypeDefinition()).ToHashSet();

            interfaces.ShouldContain(typeof(ISpanParsable<>), type.Name);
            interfaces.ShouldContain(typeof(IUtf8SpanParsable<>), type.Name);
            interfaces.ShouldContain(typeof(IComparisonOperators<,,>), type.Name);
            typeof(IUtf8SpanFormattable).IsAssignableFrom(type).ShouldBeTrue(type.Name);
            typeof(ISpanFormattable).IsAssignableFrom(type).ShouldBeTrue(type.Name);
            typeof(IConvertible).IsAssignableFrom(type).ShouldBeFalse($"{type.Name}: the wrapped type is no IConvertible");
        }

        // MinValue and MaxValue are a plain value object's alone, and the operators only where it declares them.
        typeof(Decimal128Price).GetInterfaces().ShouldContain(typeof(IMinMaxValue<Decimal128Price>));
        typeof(Decimal128Quote).GetInterfaces().ShouldNotContain(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IMinMaxValue<>));
        typeof(Decimal128Price).GetMethod("op_Addition").ShouldBeNull();
        typeof(Decimal128Amount).GetMethod("op_Addition").ShouldNotBeNull();
    }

    /// <summary>A validated value object over one goes through <c>Create</c> at every entry point.</summary>
    [Fact]
    public void A_validated_value_object_refuses_what_Create_refuses_at_every_entry_point()
    {
        foreach (var refused in new[] { "-1.50", "NaN" })
        {
            Decimal128Quote.TryFrom(Decimal128.Parse(refused, CultureInfo.InvariantCulture)).IsNone().ShouldBeTrue(refused);
            Decimal128Quote.TryParse(refused, null, out _).ShouldBeFalse(refused);
            Decimal128Quote.TryParse(refused.AsSpan(), null, out _).ShouldBeFalse(refused);
            Decimal128Quote.TryParse(Encoding.UTF8.GetBytes(refused), null, out _).ShouldBeFalse(refused);
            Should.Throw<FormatException>(() => Decimal128Quote.Parse(refused, null));
            Should.Throw<FormatException>(() => TypeDescriptor.GetConverter(typeof(Decimal128Quote)).ConvertFromInvariantString(refused));
            Should.Throw<JsonException>(() => JsonSerializer.Deserialize<Decimal128Quote>($"\"{refused}\"", new JsonSerializerOptions { NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.AllowReadingFromString | System.Text.Json.Serialization.JsonNumberHandling.AllowNamedFloatingPointLiterals }));
            Should.Throw<JsonException>(() => JsonSerializer.Deserialize<Dictionary<Decimal128Quote, int>>($"{{\"{refused}\":1}}"));
        }

        var quote = Decimal128Quote.Parse("9.90", null);
        quote.ToString().ShouldBe("9.90");
        JsonSerializer.Serialize(quote).ShouldBe("9.90");
        JsonSerializer.Deserialize<Decimal128Quote>("9.90").ShouldBe(quote);
    }

    /// <summary>The floor: a sweep that compared nothing would pass everything.</summary>
    [Fact]
    public void The_sweep_covers_the_four_types_and_both_record_shapes() => Sweeps.Count.ShouldBe(7);

    private static IReadOnlyList<string> Disagreements<TSelf, T>(T[] values)
        where TSelf : IPlainValueObject<TSelf, T>, IValueObject<TSelf, T>, ISpanParsable<TSelf>, IUtf8SpanParsable<TSelf>, IUtf8SpanFormattable, ISpanFormattable,
                      IComparable<TSelf>, IComparisonOperators<TSelf, TSelf, bool>, IMinMaxValue<TSelf>
        where T : notnull, INumberBase<T>, IComparable<T>, IMinMaxValue<T>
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

        Compare("MinValue", () => TSelf.MinValue.Value, () => T.MinValue);
        Compare("MaxValue", () => TSelf.MaxValue.Value, () => T.MaxValue);

        foreach (var raw in values)
        {
            var valueObject = TSelf.From(raw);
            var shown       = raw.ToString(null, invariant);

            Compare($"ToString() of {shown}", () => valueObject.ToString(), () => raw.ToString(null, invariant));
            Compare($"type converter to text of {shown}", () => TypeDescriptor.GetConverter(typeof(TSelf)).ConvertToInvariantString(valueObject), () => raw.ToString(null, invariant));

            foreach (var format in Formats)
            foreach (var provider in new IFormatProvider?[] { null, invariant, Comma })
            {
                var given = provider ?? invariant;
                var cell  = $"{shown} as \"{format}\" in {(provider is null ? "null" : ((CultureInfo)provider).Name.Length == 0 ? "invariant" : ((CultureInfo)provider).Name)}";

                Compare($"ToString {cell}", () => valueObject.ToString(format, provider), () => raw.ToString(format, given));
                Compare($"UTF-16 TryFormat {cell}", () => Utf16(valueObject, format, provider, 64), () => Utf16(raw, format, given, 64));
                Compare($"UTF-8 TryFormat {cell}", () => Utf8(valueObject, format, provider, 64), () => Utf8(raw, format, given, 64));
                Compare($"UTF-16 TryFormat into 2 chars {cell}", () => Utf16(valueObject, format, provider, 2), () => Utf16(raw, format, given, 2));
                Compare($"UTF-8 TryFormat into 2 bytes {cell}", () => Utf8(valueObject, format, provider, 2), () => Utf8(raw, format, given, 2));
            }

            foreach (var other in values)
            {
                var otherObject = TSelf.From(other);
                var pair        = $"{shown} and {other.ToString(null, invariant)}";

                Compare($"CompareTo {pair}", () => Math.Sign(valueObject.CompareTo(otherObject)), () => Math.Sign(raw.CompareTo(other)));
                Compare($"< {pair}", () => valueObject < otherObject, () => raw.CompareTo(other) < 0);
                Compare($"<= {pair}", () => valueObject <= otherObject, () => raw.CompareTo(other) <= 0);
                Compare($"> {pair}", () => valueObject > otherObject, () => raw.CompareTo(other) > 0);
                Compare($">= {pair}", () => valueObject >= otherObject, () => raw.CompareTo(other) >= 0);
                Compare($"Equals {pair}", () => valueObject.Equals(otherObject), () => raw.Equals(other));
                Compare($"equal hash codes {pair}", () => !valueObject.Equals(otherObject) || valueObject.GetHashCode() == otherObject.GetHashCode(), () => true);
            }
        }

        foreach (var text in Texts)
        foreach (var provider in new IFormatProvider?[] { null, invariant, Comma })
        {
            var given = provider ?? invariant;
            var cell  = $"\"{text}\" in {(provider is null ? "null" : ((CultureInfo)provider).Name.Length == 0 ? "invariant" : ((CultureInfo)provider).Name)}";

            Compare($"TryParse {cell}", () => TSelf.TryParse(text, provider, out var parsed) ? Exact(parsed.Value) : "false", () => T.TryParse(text, given, out var parsed) ? Exact(parsed) : "false");
            Compare($"TryParse span {cell}", () => TSelf.TryParse(text.AsSpan(), provider, out var parsed) ? Exact(parsed.Value) : "false", () => T.TryParse(text.AsSpan(), given, out var parsed) ? Exact(parsed) : "false");
            Compare($"TryParse UTF-8 {cell}", () => TSelf.TryParse(Encoding.UTF8.GetBytes(text), provider, out var parsed) ? Exact(parsed.Value) : "false", () => T.TryParse(Encoding.UTF8.GetBytes(text), given, out var parsed) ? Exact(parsed) : "false");
            Compare($"Parse {cell}", () => Exact(TSelf.Parse(text, provider).Value), () => T.TryParse(text, given, out var parsed) ? Exact(parsed) : throw new FormatException());

            if (provider is null)
                Compare($"type converter from {cell}", () => Exact(((TSelf)TypeDescriptor.GetConverter(typeof(TSelf)).ConvertFromInvariantString(text)!).Value), () => T.TryParse(text, invariant, out var parsed) ? Exact(parsed) : throw new FormatException());
        }

        rows.ShouldBe(2 + values.Length * (2 + Formats.Length * 3 * 5 + values.Length * 7) + Texts.Length * (3 * 4 + 1), typeof(TSelf).Name);
        return found;
    }

    /// <summary>A number's exact text: a decimal's trailing zeros are part of it, and <c>1.50</c> equals <c>1.5</c>.</summary>
    private static string Exact<T>(T value) where T : IFormattable => value.ToString(null, CultureInfo.InvariantCulture);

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
            return answer() switch
            {
                null => "null",
                IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
                var other => other.ToString() ?? "",
            };
        }
        catch (Exception exception)
        {
            return $"!{exception.GetType().Name}";
        }
    }
}
#endif
