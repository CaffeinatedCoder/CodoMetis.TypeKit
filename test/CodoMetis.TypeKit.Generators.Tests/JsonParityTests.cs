using System.Globalization;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using CodoMetis.TypeKit.Generators.Probes;
#if NET11_0_OR_GREATER
using CodoMetis.TypeKit.Generators.Tests.Net11;
#endif
using CodoMetis.TypeKit.ValueObjects;
using NodaTime;
using NodaTime.Serialization.SystemTextJson;
using NodaTime.Text;

namespace CodoMetis.TypeKit.Generators.Tests;

// The number families the probes do not cover, for the number-handling cells below.
public readonly partial record struct ParityByte : IValue<byte>;
public readonly partial record struct ParitySByte : IValue<sbyte>;
public readonly partial record struct ParityShort : IValue<short>;
public readonly partial record struct ParityUShort : IValue<ushort>;
public readonly partial record struct ParityUInt : IValue<uint>;
public readonly partial record struct ParityLong : IValue<long>;
public readonly partial record struct ParityULong : IValue<ulong>;
public readonly partial record struct ParityFloat : IValue<float>;
public readonly partial record struct ParityHalf : IValue<Half>;
public readonly partial record struct ParityInt128 : IValue<Int128>;
public readonly partial record struct ParityUInt128 : IValue<UInt128>;

/// <summary>A class value object over a number, whose <c>default</c> is null where its wrapped type's is 0.</summary>
public sealed partial record ParityClassCount : IValue<int>;

/// <summary>
/// A value object writes exactly the bytes the serializer writes for the value it wraps, under the same
/// options, as a value, as a property and as a dictionary key, and reads what the serializer reads.
/// </summary>
/// <remarks>
/// <para>
/// Before, the generated converter wrote some families itself: a <see cref="TimeOnly"/> as
/// <c>03:04:05.0000000</c> where the serializer writes <c>03:04:05</c>, <see cref="DateTime"/> and
/// <see cref="DateTimeOffset"/> keys with seven fractional digits (and <c>+</c> escaped), string keys
/// without the <see cref="JsonSerializerOptions.DictionaryKeyPolicy"/>, and a converter the host
/// registered for <see cref="Guid"/>, <see cref="DateTime"/> or a number key was ignored.
/// </para>
/// <para>
/// Every probe family, under default options, <see cref="JsonSerializerOptions.Web"/>, a converter the
/// host registers for the wrapped type (with and without its own key methods, which the serializer
/// then takes from the built-in converter) and a camel-case key policy. A NodaTime type has no JSON
/// form of its own until the options are configured for NodaTime (the serializer writes <c>{}</c>, and
/// refuses it as a key), so its cells configure them; unconfigured, the value object writes NodaTime's
/// own format (<see cref="JsonTests"/>). A <see cref="DateTime"/> is a UTC one here: the value object
/// writes every <see cref="DateTime"/> as UTC by design (<see cref="DateTimeJsonTests"/>).
/// </para>
/// </remarks>
public sealed partial class JsonParityTests
{
    private static readonly Dictionary<string, IParityCase> Families = new()
    {
        ["string"] = Case(ProbeName.From("Ab c"), "Ab c", text => text, text => text),
        ["Guid"] = Case(ProbeId.From(Guid.Parse("0199a3f4-1c00-7000-8000-000000000001")), Guid.Parse("0199a3f4-1c00-7000-8000-000000000001"), id => id.ToString("N"), text => Guid.ParseExact(text, "N")),
        ["int"] = Case(ProbeCount.From(42), 42, number => number.ToString(CultureInfo.InvariantCulture), text => int.Parse(text, CultureInfo.InvariantCulture)),
        ["decimal"] = Case(ProbeAmount.From(1.50m), 1.50m, number => number.ToString(CultureInfo.InvariantCulture), text => decimal.Parse(text, CultureInfo.InvariantCulture)),
        ["double"] = Case(ProbeRatio.From(0.25), 0.25, number => number.ToString(CultureInfo.InvariantCulture), text => double.Parse(text, CultureInfo.InvariantCulture)),
        ["bool"] = Case(ProbeFlag.From(true), true, flag => flag ? "yes" : "no", text => text == "yes"),
        ["DateTime"] = Case(ProbeTimestamp.From(new DateTime(2026, 9, 27, 3, 4, 5, DateTimeKind.Utc)), new DateTime(2026, 9, 27, 3, 4, 5, DateTimeKind.Utc), moment => moment.ToString("O", CultureInfo.InvariantCulture), text => DateTime.Parse(text, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind)),
        ["DateOnly"] = Case(ProbeDate.From(new DateOnly(2026, 9, 27)), new DateOnly(2026, 9, 27), date => date.ToString("O", CultureInfo.InvariantCulture), text => DateOnly.Parse(text, CultureInfo.InvariantCulture)),
        ["DateTimeOffset"] = Case(ProbeMoment.From(new DateTimeOffset(2026, 9, 27, 3, 4, 5, TimeSpan.FromHours(2))), new DateTimeOffset(2026, 9, 27, 3, 4, 5, TimeSpan.FromHours(2)), moment => moment.ToString("O", CultureInfo.InvariantCulture), text => DateTimeOffset.Parse(text, CultureInfo.InvariantCulture)),
        ["TimeOnly"] = Case(ProbeTime.From(new TimeOnly(3, 4, 5)), new TimeOnly(3, 4, 5), time => time.ToString("O", CultureInfo.InvariantCulture), text => TimeOnly.Parse(text, CultureInfo.InvariantCulture)),
        ["enum"] = Case(ProbeWeekday.From(DayOfWeek.Monday), DayOfWeek.Monday, day => day.ToString(), Enum.Parse<DayOfWeek>),
        ["Uri"] = Case(ProbeUri.From(new Uri("https://example.com/A")), new Uri("https://example.com/A"), uri => uri.ToString(), text => new Uri(text, UriKind.RelativeOrAbsolute)),
        ["NodaTime Instant"] = Case(ProbeInstant.From(Instant.FromUtc(2026, 9, 27, 3, 4, 5)), Instant.FromUtc(2026, 9, 27, 3, 4, 5), InstantPattern.General.Format, text => InstantPattern.General.Parse(text).Value, nodaTime: true),
        ["NodaTime LocalDate"] = Case(ProbeLocalDate.From(new LocalDate(2026, 9, 27)), new LocalDate(2026, 9, 27), LocalDatePattern.Iso.Format, text => LocalDatePattern.Iso.Parse(text).Value, nodaTime: true),
    };

    private static readonly string[] OptionSets = ["default", "Web", "host converter", "host converter without key methods", "camel-case keys"];

    public static TheoryData<string, string> Cells =>
    [
        .. from family in Families.Keys
           from optionSet in OptionSets
           select (family, optionSet)
    ];

    [Fact]
    public void Every_family_and_every_option_set_is_a_cell() => Cells.Count.ShouldBe(14 * 5);

    [Theory]
    [MemberData(nameof(Cells))]
    public void A_value_object_writes_and_reads_what_the_serializer_does_for_its_wrapped_value(string family, string optionSet)
    {
        var @case = Families[family];

        @case.AssertParity(@case.Options(optionSet), $"{family} under {optionSet}");
    }

    /// <summary>
    /// The host's converter is really in use in the host cells, so the parity there is not two built-in
    /// writes agreeing by default.
    /// </summary>
    [Fact]
    public void A_converter_the_host_registers_is_the_one_that_writes()
    {
        var options = Families["Guid"].Options("host converter");

        JsonSerializer.Serialize(ProbeId.From(Guid.Parse("0199a3f4-1c00-7000-8000-000000000001")), options).ShouldBe("\"host:0199a3f41c0070008000000000000001\"");
        JsonSerializer.Serialize(new Dictionary<ProbeCount, bool> { [ProbeCount.From(42)] = true }, Families["int"].Options("host converter")).ShouldBe("{\"key:42\":true}");
        JsonSerializer.Serialize(new Dictionary<ProbeName, int> { [ProbeName.From("Ab c")] = 1 }, Families["string"].Options("camel-case keys")).ShouldBe("{\"ab c\":1}");
    }

    /// <summary>
    /// Every number type the plan lists as one the serializer applies number handling to. Only the
    /// serializer applies it, so the plan sends these through the serializer wherever the handling
    /// changes the output; a type missing from its list is written by its converter directly, and a
    /// <see cref="long"/> value object wrote <c>123</c> where a <see cref="long"/> is written <c>"123"</c>.
    /// </summary>
    private static readonly Dictionary<string, IParityCase> Numbers = new()
    {
        ["byte"] = NumberCase(ParityByte.From(123), (byte)123),
        ["sbyte"] = NumberCase(ParitySByte.From(-12), (sbyte)-12),
        ["short"] = NumberCase(ParityShort.From(-1234), (short)-1234),
        ["ushort"] = NumberCase(ParityUShort.From(1234), (ushort)1234),
        ["int"] = NumberCase(ProbeCount.From(42), 42),
        ["uint"] = NumberCase(ParityUInt.From(123u), 123u),
        ["long"] = NumberCase(ParityLong.From(9_007_199_254_740_993L), 9_007_199_254_740_993L),
        ["ulong"] = NumberCase(ParityULong.From(18_000_000_000_000_000_000UL), 18_000_000_000_000_000_000UL),
        ["float"] = NumberCase(ParityFloat.From(0.25f), 0.25f),
        ["double"] = NumberCase(ProbeRatio.From(0.25), 0.25),
        ["decimal"] = NumberCase(ProbeAmount.From(1.50m), 1.50m),
        ["Half"] = NumberCase(ParityHalf.From((Half)0.5), (Half)0.5),
        ["Int128"] = NumberCase(ParityInt128.From(Int128.MaxValue), Int128.MaxValue),
        ["UInt128"] = NumberCase(ParityUInt128.From(UInt128.MaxValue), UInt128.MaxValue),
#if NET11_0_OR_GREATER
        // The number types .NET 11 adds, with the serializer's own converters for them (issue 212). A decimal keeps
        // its trailing zero, which the bytes must keep too.
        ["Decimal32"] = NumberCase(Decimal32Amount.From(Decimal32.Parse("1.50", CultureInfo.InvariantCulture)), Decimal32.Parse("1.50", CultureInfo.InvariantCulture)),
        ["Decimal64"] = NumberCase(Decimal64Amount.From(Decimal64.Parse("-12.340", CultureInfo.InvariantCulture)), Decimal64.Parse("-12.340", CultureInfo.InvariantCulture)),
        ["Decimal128"] = NumberCase(Decimal128Amount.From(Decimal128.Parse("79228162514264337593543950335.25", CultureInfo.InvariantCulture)), Decimal128.Parse("79228162514264337593543950335.25", CultureInfo.InvariantCulture)),
        ["BFloat16"] = NumberCase(BFloat16Amount.From(BFloat16.Parse("0.5", CultureInfo.InvariantCulture)), BFloat16.Parse("0.5", CultureInfo.InvariantCulture)),
        ["Decimal64, record class"] = NumberCase(Decimal64AmountClass.From(Decimal64.Parse("2.5", CultureInfo.InvariantCulture)), Decimal64.Parse("2.5", CultureInfo.InvariantCulture)),
        ["BFloat16, record class"] = NumberCase(BFloat16AmountClass.From(BFloat16.Parse("-2", CultureInfo.InvariantCulture)), BFloat16.Parse("-2", CultureInfo.InvariantCulture)),
        ["Decimal128, validated"] = NumberCase(Decimal128Quote.FromKnownGood(Decimal128.Parse("9.99", CultureInfo.InvariantCulture)), Decimal128.Parse("9.99", CultureInfo.InvariantCulture)),
        // Beyond what JSON writes as a number: named literals and their refusal, as for a double below.
        ["Decimal128 NaN"] = NumberCase(Decimal128Amount.From(Decimal128.NaN), Decimal128.NaN, nonFinite: true),
        ["BFloat16 infinity"] = NumberCase(BFloat16Amount.From(BFloat16.NegativeInfinity), BFloat16.NegativeInfinity, nonFinite: true),
#endif
        ["double NaN"] = NumberCase(ProbeRatio.From(double.NaN), double.NaN, nonFinite: true),
    };

    /// <summary>The number families of the .NET line the tests run on: 15, and 9 more on <c>net11.0</c>.</summary>
#if NET11_0_OR_GREATER
    private const int NumberFamilies = 24;
#else
    private const int NumberFamilies = 15;
#endif

    private static readonly JsonNumberHandling[] NumberHandlings =
    [
        JsonNumberHandling.Strict,
        JsonNumberHandling.AllowReadingFromString,
        JsonNumberHandling.WriteAsString,
        JsonNumberHandling.WriteAsString | JsonNumberHandling.AllowReadingFromString,
        JsonNumberHandling.AllowNamedFloatingPointLiterals,
        JsonNumberHandling.AllowNamedFloatingPointLiterals | JsonNumberHandling.AllowReadingFromString,
    ];

    public static TheoryData<string, JsonNumberHandling> NumberCells =>
    [
        .. from family in Numbers.Keys
           from handling in NumberHandlings
           select (family, handling)
    ];

    [Fact]
    public void Every_number_family_and_every_number_handling_is_a_cell() => NumberCells.Count.ShouldBe(NumberFamilies * 6);

    [Theory]
    [MemberData(nameof(NumberCells))]
    public void A_number_value_object_follows_the_options_number_handling_as_its_wrapped_type(string family, JsonNumberHandling handling)
    {
        var @case = Numbers[family];

        @case.AssertParity(new JsonSerializerOptions { NumberHandling = handling }, $"{family} under {handling}");
    }

    /// <summary>
    /// Number handling a resolver sets on the wrapped type's contract, beside the options' own: the serializer applies
    /// the contract's, and the value object must too.
    /// </summary>
    /// <remarks>
    /// On .NET 11 the serializer's number converters apply the options' number handling themselves when called
    /// directly, and on .NET 10 they apply none (KB-082). A plan that called the converter directly wherever the
    /// contract's handling changed nothing wrote <c>"0.25"</c> for a value object over a <see cref="double"/> where the
    /// contract said <see cref="JsonNumberHandling.Strict"/> over options that write numbers as strings; and a value
    /// object over a <c>Decimal128</c> wrote <c>1.50</c> where its contract said to write it as a string, since the
    /// plan's list of number types did not name it.
    /// </remarks>
    public static TheoryData<string, JsonNumberHandling, JsonNumberHandling> ContractCells =>
    [
        .. from family in Numbers.Keys
           from contract in NumberHandlings
           from options in new[] { JsonNumberHandling.Strict, JsonNumberHandling.WriteAsString | JsonNumberHandling.AllowReadingFromString | JsonNumberHandling.AllowNamedFloatingPointLiterals }
           where contract != options
           select (family, contract, options)
    ];

    [Fact]
    public void Every_number_family_has_a_contract_handling_cell() => ContractCells.Count.ShouldBe(NumberFamilies * (NumberHandlings.Length * 2 - 1));

    [Theory]
    [MemberData(nameof(ContractCells))]
    public void A_number_value_object_follows_its_wrapped_types_contract_number_handling(string family, JsonNumberHandling contract, JsonNumberHandling options)
    {
        var @case = Numbers[family];

        @case.AssertParity(
            new JsonSerializerOptions
            {
                NumberHandling   = options,
                TypeInfoResolver = new DefaultJsonTypeInfoResolver { Modifiers = { typeInfo => { if (typeInfo.Type == @case.WrappedType) typeInfo.NumberHandling = contract; } } },
            },
            $"{family} with {contract} on the contract under {options}");
    }

    // nonFinite: a NaN or an infinity, which the serializer refuses to write but as a named literal, and never as a
    // key; the two refusals are compared like any other outcome.
    private static ParityCase<TValueObject, T> NumberCase<TValueObject, T>(TValueObject valueObject, T raw, bool nonFinite = false)
        where TValueObject : IValueObject<TValueObject, T>
        where T : notnull, INumberBase<T> =>
        new(valueObject, raw, number => number.ToString(null, CultureInfo.InvariantCulture), text => T.Parse(text, CultureInfo.InvariantCulture), nodaTime: false, nonFinite);

    private static ParityCase<TValueObject, T> Case<TValueObject, T>(TValueObject valueObject, T raw, Func<T, string> format, Func<string, T> parse, bool nodaTime = false)
        where TValueObject : IValueObject<TValueObject, T>
        where T : notnull =>
        new(valueObject, raw, format, parse, nodaTime);

    public interface IParityCase
    {
        Type WrappedType { get; }

        JsonSerializerOptions Options(string optionSet);

        void AssertParity(JsonSerializerOptions options, string cell);
    }

    private sealed class ParityCase<TValueObject, T>(TValueObject valueObject, T raw, Func<T, string> format, Func<string, T> parse, bool nodaTime, bool nonFinite = false) : IParityCase
        where TValueObject : IValueObject<TValueObject, T>
        where T : notnull
    {
        public Type WrappedType => typeof(T);

        public JsonSerializerOptions Options(string optionSet)
        {
            var options = optionSet switch
            {
                "default" => new JsonSerializerOptions(),
                "Web" => new JsonSerializerOptions(JsonSerializerOptions.Web),
                "host converter" => new JsonSerializerOptions { Converters = { new HostConverter<T>(format, parse, withKeyMethods: true) } },
                "host converter without key methods" => new JsonSerializerOptions { Converters = { new HostConverter<T>(format, parse, withKeyMethods: false) } },
                "camel-case keys" => new JsonSerializerOptions { DictionaryKeyPolicy = JsonNamingPolicy.CamelCase },
                _ => throw new ArgumentOutOfRangeException(nameof(optionSet), optionSet, null)
            };

            return nodaTime && !optionSet.StartsWith("host", StringComparison.Ordinal) ? options.ConfigureForNodaTime(DateTimeZoneProviders.Tzdb) : options;
        }

        public void AssertParity(JsonSerializerOptions options, string cell)
        {
            var value = Outcome(() => JsonSerializer.Serialize(raw, options));
            Outcome(() => JsonSerializer.Serialize(valueObject, options)).ShouldBe(value, $"{cell}: written as a value");
            Outcome(() => JsonSerializer.Deserialize<TValueObject>(value, options)!.Value).ShouldBe(Outcome(() => JsonSerializer.Deserialize<T>(value, options)), $"{cell}: read as a value");

            var property = Outcome(() => JsonSerializer.Serialize(new Holder<T>(raw), options));
            Outcome(() => JsonSerializer.Serialize(new Holder<TValueObject>(valueObject), options)).ShouldBe(property, $"{cell}: written as a property");
            Outcome(() => JsonSerializer.Deserialize<Holder<TValueObject>>(property, options)!.Item.Value).ShouldBe(Outcome(() => JsonSerializer.Deserialize<Holder<T>>(property, options)!.Item), $"{cell}: read as a property");

            var key = Outcome(() => JsonSerializer.Serialize(new Dictionary<T, int> { [raw] = 1 }, options));
            Outcome(() => JsonSerializer.Serialize(new Dictionary<TValueObject, int> { [valueObject] = 1 }, options)).ShouldBe(key, $"{cell}: written as a dictionary key");
            Outcome(() => JsonSerializer.Deserialize<Dictionary<TValueObject, int>>(key, options)!.Keys.Single().Value).ShouldBe(Outcome(() => JsonSerializer.Deserialize<Dictionary<T, int>>(key, options)!.Keys.Single()), $"{cell}: read as a dictionary key");

            // Not two refusals agreeing: in every cell the raw type has a JSON form, as a value and as a
            // key, but for an enum or NodaTime key under a host converter without key methods, which the
            // serializer refuses, having no built-in key converter to fall back to for those types (and
            // so does the value object, asserted above).
            if (nonFinite) return;

            value.ShouldNotStartWith("!", customMessage: cell);

            if (cell.EndsWith("without key methods", StringComparison.Ordinal) && (nodaTime || typeof(T).IsEnum)) key.ShouldBe("!NotSupportedException", cell);
            else key.ShouldNotStartWith("!", customMessage: cell);
        }

        private static string Outcome<TResult>(Func<TResult> action)
        {
            try
            {
                return string.Create(CultureInfo.InvariantCulture, $"{action()}");
            }
            catch (Exception exception)
            {
                return $"!{exception.GetType().Name}";
            }
        }
    }

    public sealed record Holder<T>(T Item);

    /// <summary>
    /// A converter the host registers for a wrapped type, writing a form no built-in converter writes,
    /// so a cell passes only where both sides really went through it.
    /// </summary>
    private sealed class HostConverter<T>(Func<T, string> format, Func<string, T> parse, bool withKeyMethods) : JsonConverter<T>
    {
        public override T Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => parse(reader.GetString()!["host:".Length..]);

        public override void Write(Utf8JsonWriter writer, T value, JsonSerializerOptions options) => writer.WriteStringValue($"host:{format(value)}");

        public override T ReadAsPropertyName(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
            withKeyMethods ? parse(reader.GetString()!["key:".Length..]) : base.ReadAsPropertyName(ref reader, typeToConvert, options);

        public override void WriteAsPropertyName(Utf8JsonWriter writer, T value, JsonSerializerOptions options)
        {
            if (withKeyMethods) writer.WritePropertyName($"key:{format(value)}");
            else base.WriteAsPropertyName(writer, value!, options);
        }
    }
}
