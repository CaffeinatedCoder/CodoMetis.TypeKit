using System.Globalization;
using System.Numerics;

namespace CodoMetis.TypeKit.Facts;

/// <summary>
/// design/knowledge/KB-083: .NET 11 formats a <see cref="double"/>, a <see cref="float"/> and a <see cref="Half"/>
/// as a hexadecimal float under <c>"X"</c>, with the culture's decimal separator, where .NET 10 throws; the default
/// styles read no hex float on either; <c>INumberBase&lt;TSelf&gt;.TryParsePartial</c> is new in .NET 11.
/// </summary>
public sealed class KB083
{
    private static readonly CultureInfo Comma = CultureInfo.GetCultureInfo("de-DE");

    [Fact]
    public void X_is_a_hex_float_on_NET_11_and_a_FormatException_on_NET_10()
    {
#if NET11_0_OR_GREATER
        1.5.ToString("X", CultureInfo.InvariantCulture).ShouldBe("0X1.8P+0");
        1.5.ToString("x", CultureInfo.InvariantCulture).ShouldBe("0x1.8p+0");
        1.5.ToString("X", Comma).ShouldBe("0X1,8P+0");
        (-0.1).ToString("X", CultureInfo.InvariantCulture).ShouldBe("-0X1.999999999999AP-4");
        1.5.ToString("X4", CultureInfo.InvariantCulture).ShouldBe("0X1.8000P+0");
        1.5f.ToString("X", CultureInfo.InvariantCulture).ShouldBe("0X1.8P+0");
        ((Half)1.5).ToString("X", CultureInfo.InvariantCulture).ShouldBe("0X1.8P+0");
#else
        Should.Throw<FormatException>(() => 1.5.ToString("X", CultureInfo.InvariantCulture));
        Should.Throw<FormatException>(() => 1.5f.ToString("x", CultureInfo.InvariantCulture));
        Should.Throw<FormatException>(() => ((Half)1.5).ToString("X", CultureInfo.InvariantCulture));
#endif
        double.NaN.ToString("X", CultureInfo.InvariantCulture).ShouldBe("NaN");
    }

    [Theory]
    [InlineData("0x1.8p0")]
    [InlineData("0X1.8P+0")]
    [InlineData("0X1,8P+0")]
    [InlineData("1.8p0")]
    public void The_default_styles_read_no_hex_float(string text)
    {
        double.TryParse(text, CultureInfo.InvariantCulture, out _).ShouldBeFalse();
        float.TryParse(text, CultureInfo.InvariantCulture, out _).ShouldBeFalse();
        Half.TryParse(text, CultureInfo.InvariantCulture, out _).ShouldBeFalse();
    }

    [Fact]
    public void TryParsePartial_is_new_on_INumberBase()
    {
        var partial = typeof(INumberBase<>).GetMethods().Where(method => method.Name == "TryParsePartial").ToList();
#if NET11_0_OR_GREATER
        partial.Count.ShouldBe(3);
        Enum.GetNames<NumberStyles>().ShouldContain("HexFloat");
#else
        partial.ShouldBeEmpty();
        Enum.GetNames<NumberStyles>().ShouldNotContain("HexFloat");
#endif
    }
}
