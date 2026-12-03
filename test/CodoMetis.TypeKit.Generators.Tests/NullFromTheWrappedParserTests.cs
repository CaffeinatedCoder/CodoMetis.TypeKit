using System.ComponentModel;
using CodoMetis.TypeKit.Generators.Probes;
using CodoMetis.TypeKit.ValueObjects;

namespace CodoMetis.TypeKit.Generators.Tests;

// Wrapped types whose own parsing answers null for empty text, one per way the generators reach a parser
// (#358): a static Parse(string), IParsable, and ISpanParsable with IUtf8SpanParsable. Each reads any
// other text as an instance holding it.

/// <summary>Parsed through its static <c>Parse(string)</c>, which answers <see langword="null"/> for empty text.</summary>
public sealed class NullingStatic
{
    public string Text { get; private init; } = "";

    public static NullingStatic? Parse(string text) => text.Length == 0 ? null : new NullingStatic { Text = text };
}

/// <summary>Parsed through <c>IParsable</c>, whose <c>TryParse</c> answers <see langword="true"/> with <see langword="null"/> for empty text.</summary>
public sealed class NullingParsable : IParsable<NullingParsable>
{
    public string Text { get; private init; } = "";

    public static NullingParsable Parse(string s, IFormatProvider? provider) => s.Length == 0 ? null! : new NullingParsable { Text = s };

    public static bool TryParse(string? s, IFormatProvider? provider, out NullingParsable result)
    {
        result = string.IsNullOrEmpty(s) ? null! : new NullingParsable { Text = s };
        return s is not null;
    }
}

/// <summary>Parsed through <c>ISpanParsable</c> and <c>IUtf8SpanParsable</c>, each answering <see langword="true"/> with <see langword="null"/> for empty text.</summary>
public sealed class NullingSpanParsable : ISpanParsable<NullingSpanParsable>, IUtf8SpanParsable<NullingSpanParsable>
{
    public string Text { get; private init; } = "";

    private static NullingSpanParsable Read(string text) => text.Length == 0 ? null! : new NullingSpanParsable { Text = text };

    public static NullingSpanParsable Parse(string s, IFormatProvider? provider) => Read(s);

    public static NullingSpanParsable Parse(ReadOnlySpan<char> s, IFormatProvider? provider) => Read(s.ToString());

    public static NullingSpanParsable Parse(ReadOnlySpan<byte> utf8Text, IFormatProvider? provider) => Read(System.Text.Encoding.UTF8.GetString(utf8Text));

    public static bool TryParse(string? s, IFormatProvider? provider, out NullingSpanParsable result)
    {
        result = Read(s ?? "");
        return s is not null;
    }

    public static bool TryParse(ReadOnlySpan<char> s, IFormatProvider? provider, out NullingSpanParsable result)
    {
        result = Read(s.ToString());
        return true;
    }

    public static bool TryParse(ReadOnlySpan<byte> utf8Text, IFormatProvider? provider, out NullingSpanParsable result)
    {
        result = Read(System.Text.Encoding.UTF8.GetString(utf8Text));
        return true;
    }
}

public readonly partial record struct OverNullingStatic : IValue<NullingStatic>;

public readonly partial record struct OverNullingParsable : IValue<NullingParsable>;

public readonly partial record struct OverNullingSpanParsable : IValue<NullingSpanParsable>;

/// <summary>A record class over one, whose reference is the other thing that may not be null.</summary>
public sealed partial record OverNullingSpanParsableRecord : IValue<NullingSpanParsable>;

/// <summary>
/// A struct whose string <c>TryParse</c> refuses <see langword="null"/> and whose span <c>TryParse</c> reads
/// any characters, none included (#359): a null string handed to the span overload is an empty span.
/// </summary>
public readonly record struct EmptyAccepting : ISpanParsable<EmptyAccepting>
{
    public string? Text { get; private init; }

    public static EmptyAccepting Parse(string s, IFormatProvider? provider) => new() { Text = s };

    public static EmptyAccepting Parse(ReadOnlySpan<char> s, IFormatProvider? provider) => new() { Text = s.ToString() };

    public static bool TryParse(string? s, IFormatProvider? provider, out EmptyAccepting result)
    {
        result = new() { Text = s };
        return s is not null;
    }

    public static bool TryParse(ReadOnlySpan<char> s, IFormatProvider? provider, out EmptyAccepting result)
    {
        result = new() { Text = s.ToString() };
        return true;
    }
}

/// <summary>An <c>IParsable</c> alone, whose <c>TryParse</c> reads a null string as a value: no text is no value object's text.</summary>
public readonly record struct NullAccepting : IParsable<NullAccepting>
{
    public string? Text { get; private init; }

    public static NullAccepting Parse(string s, IFormatProvider? provider) => new() { Text = s };

    public static bool TryParse(string? s, IFormatProvider? provider, out NullAccepting result)
    {
        result = new() { Text = s };
        return true;
    }
}

public readonly partial record struct OverEmptyAccepting : IValue<EmptyAccepting>;

public readonly partial record struct OverNullAccepting : IValue<NullAccepting>;

/// <summary>
/// A wrapped parser that answers null has read nothing (#358), and a null string is no text (#359). Every
/// generated text entry point wrapped the null, or read the null string, where <c>From(null)</c> throws.
/// </summary>
public sealed class NullFromTheWrappedParserTests
{
    private static bool TryParse<T>(string? text, out T? result) where T : IParsable<T> => T.TryParse(text, null, out result);

    private static T Parse<T>(string text) where T : IParsable<T> => T.Parse(text, null);

    private static void ShouldRefuseWithoutQuoting(Action parse, string valueObject, string wrapped)
    {
        var refusal = Should.Throw<FormatException>(parse);

        refusal.Message.ShouldStartWith($"{valueObject} could not read the input as {wrapped}.");
        refusal.InnerException.ShouldBeNull();
    }

    [Fact]
    public void A_static_Parse_that_answers_null_is_a_refusal()
    {
        ShouldRefuseWithoutQuoting(() => OverNullingStatic.Parse("", null), nameof(OverNullingStatic), nameof(NullingStatic));
        ShouldRefuseWithoutQuoting(() => Parse<OverNullingStatic>(""), nameof(OverNullingStatic), nameof(NullingStatic));
        OverNullingStatic.TryParse("", null, out var refused).ShouldBeFalse();
        refused.ShouldBe(default(OverNullingStatic));
        TryParse<OverNullingStatic>("", out _).ShouldBeFalse();

        OverNullingStatic.Parse("abc", null).Value.Text.ShouldBe("abc");
        OverNullingStatic.TryParse("abc", null, out var read).ShouldBeTrue();
        read.Value.Text.ShouldBe("abc");
    }

    [Fact]
    public void A_TryParse_that_answers_true_with_null_is_a_refusal()
    {
        ShouldRefuseWithoutQuoting(() => OverNullingParsable.Parse("", null), nameof(OverNullingParsable), nameof(NullingParsable));
        OverNullingParsable.TryParse("", null, out _).ShouldBeFalse();
        TryParse<OverNullingParsable>("", out _).ShouldBeFalse();

        OverNullingParsable.Parse("abc", null).Value.Text.ShouldBe("abc");
        OverNullingParsable.TryParse("abc", null, out var read).ShouldBeTrue();
        read.Value.Text.ShouldBe("abc");
    }

    [Fact]
    public void A_span_or_UTF8_TryParse_that_answers_true_with_null_is_a_refusal()
    {
        ShouldRefuseWithoutQuoting(() => OverNullingSpanParsable.Parse("", null), nameof(OverNullingSpanParsable), nameof(NullingSpanParsable));
        ShouldRefuseWithoutQuoting(() => OverNullingSpanParsable.Parse(ReadOnlySpan<char>.Empty, null), nameof(OverNullingSpanParsable), nameof(NullingSpanParsable));
        ShouldRefuseWithoutQuoting(() => OverNullingSpanParsable.Parse(ReadOnlySpan<byte>.Empty, null), nameof(OverNullingSpanParsable), nameof(NullingSpanParsable));
        OverNullingSpanParsable.TryParse("", null, out _).ShouldBeFalse();
        OverNullingSpanParsable.TryParse(ReadOnlySpan<char>.Empty, null, out _).ShouldBeFalse();
        OverNullingSpanParsable.TryParse(ReadOnlySpan<byte>.Empty, null, out _).ShouldBeFalse();

        OverNullingSpanParsable.Parse("abc".AsSpan(), null).Value.Text.ShouldBe("abc");
        OverNullingSpanParsable.TryParse("abc"u8, null, out var read).ShouldBeTrue();
        read.Value.Text.ShouldBe("abc");
    }

    /// <summary>A record class is itself a reference: neither it nor what it wraps comes back null.</summary>
    [Fact]
    public void A_record_class_over_such_a_type_refuses_the_same()
    {
        ShouldRefuseWithoutQuoting(() => OverNullingSpanParsableRecord.Parse("", null), nameof(OverNullingSpanParsableRecord), nameof(NullingSpanParsable));
        OverNullingSpanParsableRecord.TryParse("", null, out var refused).ShouldBeFalse();
        refused.ShouldBeNull();
        OverNullingSpanParsableRecord.TryParse(ReadOnlySpan<char>.Empty, null, out _).ShouldBeFalse();
        OverNullingSpanParsableRecord.TryParse(ReadOnlySpan<byte>.Empty, null, out _).ShouldBeFalse();
        OverNullingSpanParsableRecord.Parse("abc", null).Value.Text.ShouldBe("abc");
    }

    /// <summary>The type converter parses text as <c>Parse</c> does, so it refuses what <c>Parse</c> refuses.</summary>
    [Theory]
    [InlineData(typeof(OverNullingStatic))]
    [InlineData(typeof(OverNullingParsable))]
    [InlineData(typeof(OverNullingSpanParsable))]
    [InlineData(typeof(OverNullingSpanParsableRecord))]
    public void The_type_converter_refuses_a_null_from_the_wrapped_parser(Type valueObject)
    {
        var converter = TypeDescriptor.GetConverter(valueObject);

        Should.Throw<FormatException>(() => converter.ConvertFromInvariantString("")).Message.ShouldStartWith($"{valueObject.Name} could not read the input as ");
        converter.ConvertFromInvariantString("abc").ShouldNotBeNull();
    }

    /// <summary>What every other way in already said: null is refused by name.</summary>
    [Fact]
    public void From_refuses_null_as_before()
    {
        Should.Throw<ArgumentNullException>(() => OverNullingStatic.From(null!));
        Should.Throw<ArgumentNullException>(() => OverNullingSpanParsableRecord.From(null!));
    }

    /// <summary>
    /// A null string is <see langword="false"/> from every generated <c>TryParse(string?)</c>, whatever the wrapped
    /// type's parser makes of it, and <c>ArgumentNullException</c> from <c>Parse</c> (#359). Over a span-parsable
    /// type the string is read as characters, and a span parser that reads none answered <see langword="true"/>.
    /// </summary>
    [Fact]
    public void A_null_string_is_no_text_whatever_the_wrapped_parser_reads()
    {
        EmptyAccepting.TryParse((string?)null, null, out _).ShouldBeFalse();
        OverEmptyAccepting.TryParse((string?)null, null, out var fromNull).ShouldBeFalse();
        fromNull.ShouldBe(default(OverEmptyAccepting));
        TryParse<OverEmptyAccepting>(null, out _).ShouldBeFalse();
        Should.Throw<ArgumentNullException>(() => OverEmptyAccepting.Parse((string)null!, null));

        // The empty string is text, which this wrapped type reads.
        OverEmptyAccepting.TryParse("", null, out var fromEmpty).ShouldBeTrue();
        fromEmpty.Value.Text.ShouldBe("");
        OverEmptyAccepting.TryParse(ReadOnlySpan<char>.Empty, null, out _).ShouldBeTrue();

        NullAccepting.TryParse(null, null, out _).ShouldBeTrue();
        OverNullAccepting.TryParse(null, null, out _).ShouldBeFalse();
        TryParse<OverNullAccepting>(null, out _).ShouldBeFalse();
        OverNullAccepting.TryParse("", null, out _).ShouldBeTrue();
    }

    /// <summary>The same over the wrapped types the generators parse in every other way: none reads a null string.</summary>
    [Fact]
    public void A_null_string_is_false_from_every_probe()
    {
        ProbeName.TryParse(null, null, out _).ShouldBeFalse();
        ProbeId.TryParse((string?)null, null, out _).ShouldBeFalse();
        ProbeCount.TryParse((string?)null, null, out _).ShouldBeFalse();
        ProbeAmount.TryParse((string?)null, null, out _).ShouldBeFalse();
        OverNullingStatic.TryParse(null, null, out _).ShouldBeFalse();
        OverNullingParsable.TryParse(null, null, out _).ShouldBeFalse();
        OverNullingSpanParsable.TryParse((string?)null, null, out _).ShouldBeFalse();
    }
}
