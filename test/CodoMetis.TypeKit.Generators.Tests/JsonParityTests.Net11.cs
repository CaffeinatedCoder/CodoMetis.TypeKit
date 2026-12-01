// System.Text.Json 11's own settings: the type-level JsonNamingPolicyAttribute and JsonIgnoreAttribute and
// JsonSerializerOptions.TypeClassifiers have no net10.0 counterpart, so this half runs on the net11.0 leg only.
#if NET11_0_OR_GREATER
using System.Collections;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using CodoMetis.TypeKit.Generators.Probes;
using CodoMetis.TypeKit.Oracles;
using CodoMetis.TypeKit.ValueObjects;

namespace CodoMetis.TypeKit.Generators.Tests;

/// <summary>
/// The settings System.Text.Json 11 adds (issue #318): a naming policy and an ignore condition on a type, a member's
/// naming policy over its type's, and type classifiers in the options. Under each, a value object as a property, as an
/// element of a list and as a dictionary key writes the bytes its wrapped type writes and reads what it reads, under
/// the reflection resolver and under a source-generated context.
/// </summary>
/// <remarks>
/// A setting on a type is a holder type here: <see cref="TypeNamed{T}"/> and the others carry the value three ways,
/// and the cell compares the holder over the value object with the holder over the wrapped type. The wrapped type's
/// default (0, an empty <see cref="Guid"/>, an empty string) is a family of its own, since the type-level ignore
/// conditions turn on it.
/// </remarks>
public sealed partial class JsonParityTests
{
    private static readonly Dictionary<string, Net11ParityCase> Net11Families = new()
    {
        ["string"] = Net11Case(ProbeName.From("Ab c"), "Ab c"),
        ["string, a class value object"] = Net11Case(ProbeLabel.From("Ab c"), "Ab c"),
        ["Guid"] = Net11Case(ProbeId.From(Guid.Parse("0199a3f4-1c00-7000-8000-000000000001")), Guid.Parse("0199a3f4-1c00-7000-8000-000000000001")),
        ["int"] = Net11Case(ProbeCount.From(42), 42),
        ["decimal"] = Net11Case(ProbeAmount.From(1.50m), 1.50m),
        ["double"] = Net11Case(ProbeRatio.From(0.25), 0.25),
        ["bool"] = Net11Case(ProbeFlag.From(true), true),
        ["DateTime"] = Net11Case(ProbeTimestamp.From(new DateTime(2026, 9, 27, 3, 4, 5, DateTimeKind.Utc)), new DateTime(2026, 9, 27, 3, 4, 5, DateTimeKind.Utc)),
        ["DateOnly"] = Net11Case(ProbeDate.From(new DateOnly(2026, 9, 27)), new DateOnly(2026, 9, 27)),
        ["DateTimeOffset"] = Net11Case(ProbeMoment.From(new DateTimeOffset(2026, 9, 27, 3, 4, 5, TimeSpan.FromHours(2))), new DateTimeOffset(2026, 9, 27, 3, 4, 5, TimeSpan.FromHours(2))),
        ["TimeOnly"] = Net11Case(ProbeTime.From(new TimeOnly(3, 4, 5)), new TimeOnly(3, 4, 5)),
        ["enum"] = Net11Case(ProbeWeekday.From(DayOfWeek.Monday), DayOfWeek.Monday),
        ["Uri"] = Net11Case(ProbeUri.From(new Uri("https://example.com/A")), new Uri("https://example.com/A")),
        ["int zero"] = Net11Case(ProbeCount.From(0), 0),
        ["Guid empty"] = Net11Case(ProbeId.From(Guid.Empty), Guid.Empty),
        ["string empty"] = Net11Case(ProbeName.From(""), ""),
        ["int zero, a class value object"] = Net11Case(ParityClassCount.From(0), 0),
    };

    private static readonly string[] Net11Settings =
    [
        "naming policy on the type",
        "a member's naming policy over the type's",
        "ignore on the type, when writing default",
        "ignore on the type, when writing null",
        "type classifiers in the options",
    ];

    private static readonly string[] Resolvers = ["reflection", "source-generated context"];

    private static (string Family, string Setting, string Resolver)[] Net11Cells =>
    [
        .. from family in Net11Families.Keys
           from setting in Net11Settings
           from resolver in Resolvers
           select (family, setting, resolver)
    ];

    [Fact]
    public void Every_family_every_System_Text_Json_11_setting_and_both_resolvers_are_a_cell() => Net11Cells.Length.ShouldBe(17 * 5 * 2);

    /// <summary>
    /// Every cell, swept at once and judged against <c>test/oracles/candidates.json</c>. The options carry
    /// <see cref="ValueObjectJsonModifiers.WhenWritingDefault"/>, without which a class value object over its wrapped
    /// type's default is written where the wrapped type is left out (#324, <see cref="ValueObjectJsonModifierTests"/>).
    /// </summary>
    [Fact]
    public void Under_System_Text_Json_11_s_settings_a_value_object_writes_and_reads_what_its_wrapped_value_does()
    {
        var failures = new List<string>();

        foreach (var (family, setting, resolver) in Net11Cells)
        {
            var @case = Net11Families[family];
            var options = Net11Options(setting, resolver);
            var holder = Net11Holder(setting);
            var cell = $"{family} under {setting}, {resolver}";

            var raw = Outcome(() => JsonSerializer.Serialize(@case.Fill(holder, @case.RawType, @case.Raw), holder.MakeGenericType(@case.RawType), options));
            var written = Outcome(() => JsonSerializer.Serialize(@case.Fill(holder, @case.ValueObjectType, @case.ValueObject), holder.MakeGenericType(@case.ValueObjectType), options));
            if (written != raw) failures.Add($"{cell}: written {written}, the wrapped type {raw}");

            // Read back through each holder and written again: the same bytes, so each of the three places read the same value.
            var read = Outcome(() => RoundTrip(raw, holder.MakeGenericType(@case.ValueObjectType), options));
            var readRaw = Outcome(() => RoundTrip(raw, holder.MakeGenericType(@case.RawType), options));
            if (read != readRaw) failures.Add($"{cell}: read back {read}, the wrapped type {readRaw}");

            // Not two refusals agreeing: the wrapped type has a JSON form in every cell.
            if (raw.StartsWith('!')) failures.Add($"{cell}: the wrapped type is refused, {raw}");
        }

        Candidates.Verdict(nameof(JsonParityTests), failures, "A value object's JSON differs from its wrapped type's under System.Text.Json 11's settings",
                           method: nameof(Under_System_Text_Json_11_s_settings_a_value_object_writes_and_reads_what_its_wrapped_value_does));
    }

    /// <summary>
    /// Each setting is in force in its cells, so a passing cell is not two writes agreeing because the setting did
    /// nothing.
    /// </summary>
    [Theory]
    [InlineData("reflection")]
    [InlineData("source-generated context")]
    public void Each_setting_changes_what_the_holder_writes(string resolver)
    {
        string Written<THolder>(THolder holder, string setting) => JsonSerializer.Serialize(holder, Net11Options(setting, resolver));

        Written(new TypeNamed<ProbeCount> { ItemValue = ProbeCount.From(1), ItemList = [], ByKey = [] }, "naming policy on the type")
            .ShouldBe("""{"itemValue":1,"itemList":[],"byKey":{}}""");
        Written(new MemberNamedOverType<ProbeCount> { ItemValue = ProbeCount.From(1), ItemList = [], ByKey = [] }, "a member's naming policy over the type's")
            .ShouldBe("""{"item_value":1,"ITEM-LIST":[],"BY-KEY":{}}""");
        Written(new IgnoredWhenDefault<ProbeCount> { ItemValue = ProbeCount.From(0), ItemList = [], ByKey = [] }, "ignore on the type, when writing default")
            .ShouldBe("""{"ItemList":[],"ByKey":{}}""");
        Written(new IgnoredWhenNull<ProbeLabel> { ItemValue = null, ItemList = [], ByKey = [] }, "ignore on the type, when writing null")
            .ShouldBe("""{"ItemList":[],"ByKey":{}}""");
    }

    /// <summary>The classifiers are asked for a union or a polymorphic type only: never for a value object, which has its converter.</summary>
    [Theory]
    [InlineData("reflection")]
    [InlineData("source-generated context")]
    public void A_classifier_is_never_asked_about_a_value_object(string resolver)
    {
        var options = Net11Options("type classifiers in the options", resolver);
        var recorder = options.TypeClassifiers.OfType<RecordingClassifier>().Single();

        foreach (var @case in Net11Families.Values)
        {
            var holder = typeof(Plain<>).MakeGenericType(@case.ValueObjectType);
            RoundTrip(JsonSerializer.Serialize(@case.Fill(typeof(Plain<>), @case.ValueObjectType, @case.ValueObject), holder, options), holder, options);
        }

        recorder.Asked.ShouldBeEmpty();

        // The control: a union read with the same options is asked about, so the recorder is in the chain.
        JsonSerializer.Deserialize("1", typeof(NumberOrText), options);
        recorder.Asked.ShouldBe([typeof(NumberOrText)]);
    }

    public union NumberOrText(int, string);

    private static Type Net11Holder(string setting) => setting switch
    {
        "naming policy on the type" => typeof(TypeNamed<>),
        "a member's naming policy over the type's" => typeof(MemberNamedOverType<>),
        "ignore on the type, when writing default" => typeof(IgnoredWhenDefault<>),
        "ignore on the type, when writing null" => typeof(IgnoredWhenNull<>),
        "type classifiers in the options" => typeof(Plain<>),
        _ => throw new ArgumentOutOfRangeException(nameof(setting), setting, null),
    };

    private static JsonSerializerOptions Net11Options(string setting, string resolver)
    {
        var options = new JsonSerializerOptions
        {
            // With the modifier an ignore-default condition compares a value object's wrapped value (#324); it does nothing else.
            TypeInfoResolver = (resolver switch
            {
                "reflection" => new DefaultJsonTypeInfoResolver(),
                "source-generated context" => (IJsonTypeInfoResolver)Net11ParityJson.Default,
                _ => throw new ArgumentOutOfRangeException(nameof(resolver), resolver, null),
            }).WithAddedModifier(ValueObjectJsonModifiers.WhenWritingDefault),
        };

        if (setting == "type classifiers in the options")
        {
            options.TypeClassifiers.Add(new RecordingClassifier());
            options.TypeClassifiers.Add(new JsonUnionTypeStructuralClassifier());
        }

        return options;
    }

    private static string RoundTrip(string json, Type type, JsonSerializerOptions options) =>
        JsonSerializer.Serialize(JsonSerializer.Deserialize(json, type, options), type, options);

    private static string Outcome(Func<string> action)
    {
        try
        {
            return action();
        }
        catch (Exception exception)
        {
            return $"!{exception.GetType().Name}";
        }
    }

    private static Net11ParityCase Net11Case<TValueObject, T>(TValueObject valueObject, T raw)
        where TValueObject : IValueObject<TValueObject, T>
        where T : notnull =>
        new(valueObject, raw, typeof(TValueObject), typeof(T));

    private sealed record Net11ParityCase(object ValueObject, object Raw, Type ValueObjectType, Type RawType)
    {
        /// <summary>The holder over <paramref name="type"/> with the value as a property, the one element of a list and the one key.</summary>
        public object Fill(Type holder, Type type, object value)
        {
            var closed = holder.MakeGenericType(type);
            var instance = Activator.CreateInstance(closed)!;
            var list = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(type))!;
            list.Add(value);
            var dictionary = (IDictionary)Activator.CreateInstance(typeof(Dictionary<,>).MakeGenericType(type, typeof(int)))!;
            dictionary.Add(value, 1);
            closed.GetProperty("ItemValue")!.SetValue(instance, value);
            closed.GetProperty("ItemList")!.SetValue(instance, list);
            closed.GetProperty("ByKey")!.SetValue(instance, dictionary);
            return instance;
        }
    }

    [JsonNamingPolicy(JsonKnownNamingPolicy.CamelCase)]
    public sealed class TypeNamed<T> where T : notnull
    {
        public T? ItemValue { get; set; }
        public List<T> ItemList { get; set; } = [];
        public Dictionary<T, int> ByKey { get; set; } = [];
    }

    [JsonNamingPolicy(JsonKnownNamingPolicy.KebabCaseUpper)]
    public sealed class MemberNamedOverType<T> where T : notnull
    {
        [JsonNamingPolicy(JsonKnownNamingPolicy.SnakeCaseLower)]
        public T? ItemValue { get; set; }
        public List<T> ItemList { get; set; } = [];
        public Dictionary<T, int> ByKey { get; set; } = [];
    }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public sealed class IgnoredWhenDefault<T> where T : notnull
    {
        public T? ItemValue { get; set; }
        public List<T> ItemList { get; set; } = [];
        public Dictionary<T, int> ByKey { get; set; } = [];
    }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public sealed class IgnoredWhenNull<T> where T : notnull
    {
        public T? ItemValue { get; set; }
        public List<T> ItemList { get; set; } = [];
        public Dictionary<T, int> ByKey { get; set; } = [];
    }

    public sealed class Plain<T> where T : notnull
    {
        public T? ItemValue { get; set; }
        public List<T> ItemList { get; set; } = [];
        public Dictionary<T, int> ByKey { get; set; } = [];
    }

    /// <summary>Records each type it is asked about and classifies none, so the serializer's own classifier decides.</summary>
    private sealed class RecordingClassifier : JsonTypeClassifierFactory
    {
        public List<Type> Asked { get; } = [];

        public override bool CanClassify(JsonTypeClassifierContext context)
        {
            Asked.Add(context.DeclaringType);
            return false;
        }

        public override JsonTypeClassifier CreateJsonClassifier(JsonTypeClassifierContext context, JsonSerializerOptions options) =>
            throw new NotSupportedException();
    }
}

// Each holder over every value object and wrapped type the cells use; a context lists no type it was not given.
[JsonSerializable(typeof(JsonParityTests.TypeNamed<DateOnly>))]
[JsonSerializable(typeof(JsonParityTests.TypeNamed<DateTime>))]
[JsonSerializable(typeof(JsonParityTests.TypeNamed<DateTimeOffset>))]
[JsonSerializable(typeof(JsonParityTests.TypeNamed<DayOfWeek>))]
[JsonSerializable(typeof(JsonParityTests.TypeNamed<Guid>))]
[JsonSerializable(typeof(JsonParityTests.TypeNamed<ParityClassCount>))]
[JsonSerializable(typeof(JsonParityTests.TypeNamed<ProbeAmount>))]
[JsonSerializable(typeof(JsonParityTests.TypeNamed<ProbeCount>))]
[JsonSerializable(typeof(JsonParityTests.TypeNamed<ProbeDate>))]
[JsonSerializable(typeof(JsonParityTests.TypeNamed<ProbeFlag>))]
[JsonSerializable(typeof(JsonParityTests.TypeNamed<ProbeId>))]
[JsonSerializable(typeof(JsonParityTests.TypeNamed<ProbeLabel>))]
[JsonSerializable(typeof(JsonParityTests.TypeNamed<ProbeMoment>))]
[JsonSerializable(typeof(JsonParityTests.TypeNamed<ProbeName>))]
[JsonSerializable(typeof(JsonParityTests.TypeNamed<ProbeRatio>))]
[JsonSerializable(typeof(JsonParityTests.TypeNamed<ProbeTime>))]
[JsonSerializable(typeof(JsonParityTests.TypeNamed<ProbeTimestamp>))]
[JsonSerializable(typeof(JsonParityTests.TypeNamed<ProbeUri>))]
[JsonSerializable(typeof(JsonParityTests.TypeNamed<ProbeWeekday>))]
[JsonSerializable(typeof(JsonParityTests.TypeNamed<TimeOnly>))]
[JsonSerializable(typeof(JsonParityTests.TypeNamed<Uri>))]
[JsonSerializable(typeof(JsonParityTests.TypeNamed<bool>))]
[JsonSerializable(typeof(JsonParityTests.TypeNamed<decimal>))]
[JsonSerializable(typeof(JsonParityTests.TypeNamed<double>))]
[JsonSerializable(typeof(JsonParityTests.TypeNamed<int>))]
[JsonSerializable(typeof(JsonParityTests.TypeNamed<string>))]
[JsonSerializable(typeof(JsonParityTests.MemberNamedOverType<DateOnly>))]
[JsonSerializable(typeof(JsonParityTests.MemberNamedOverType<DateTime>))]
[JsonSerializable(typeof(JsonParityTests.MemberNamedOverType<DateTimeOffset>))]
[JsonSerializable(typeof(JsonParityTests.MemberNamedOverType<DayOfWeek>))]
[JsonSerializable(typeof(JsonParityTests.MemberNamedOverType<Guid>))]
[JsonSerializable(typeof(JsonParityTests.MemberNamedOverType<ParityClassCount>))]
[JsonSerializable(typeof(JsonParityTests.MemberNamedOverType<ProbeAmount>))]
[JsonSerializable(typeof(JsonParityTests.MemberNamedOverType<ProbeCount>))]
[JsonSerializable(typeof(JsonParityTests.MemberNamedOverType<ProbeDate>))]
[JsonSerializable(typeof(JsonParityTests.MemberNamedOverType<ProbeFlag>))]
[JsonSerializable(typeof(JsonParityTests.MemberNamedOverType<ProbeId>))]
[JsonSerializable(typeof(JsonParityTests.MemberNamedOverType<ProbeLabel>))]
[JsonSerializable(typeof(JsonParityTests.MemberNamedOverType<ProbeMoment>))]
[JsonSerializable(typeof(JsonParityTests.MemberNamedOverType<ProbeName>))]
[JsonSerializable(typeof(JsonParityTests.MemberNamedOverType<ProbeRatio>))]
[JsonSerializable(typeof(JsonParityTests.MemberNamedOverType<ProbeTime>))]
[JsonSerializable(typeof(JsonParityTests.MemberNamedOverType<ProbeTimestamp>))]
[JsonSerializable(typeof(JsonParityTests.MemberNamedOverType<ProbeUri>))]
[JsonSerializable(typeof(JsonParityTests.MemberNamedOverType<ProbeWeekday>))]
[JsonSerializable(typeof(JsonParityTests.MemberNamedOverType<TimeOnly>))]
[JsonSerializable(typeof(JsonParityTests.MemberNamedOverType<Uri>))]
[JsonSerializable(typeof(JsonParityTests.MemberNamedOverType<bool>))]
[JsonSerializable(typeof(JsonParityTests.MemberNamedOverType<decimal>))]
[JsonSerializable(typeof(JsonParityTests.MemberNamedOverType<double>))]
[JsonSerializable(typeof(JsonParityTests.MemberNamedOverType<int>))]
[JsonSerializable(typeof(JsonParityTests.MemberNamedOverType<string>))]
[JsonSerializable(typeof(JsonParityTests.IgnoredWhenDefault<DateOnly>))]
[JsonSerializable(typeof(JsonParityTests.IgnoredWhenDefault<DateTime>))]
[JsonSerializable(typeof(JsonParityTests.IgnoredWhenDefault<DateTimeOffset>))]
[JsonSerializable(typeof(JsonParityTests.IgnoredWhenDefault<DayOfWeek>))]
[JsonSerializable(typeof(JsonParityTests.IgnoredWhenDefault<Guid>))]
[JsonSerializable(typeof(JsonParityTests.IgnoredWhenDefault<ParityClassCount>))]
[JsonSerializable(typeof(JsonParityTests.IgnoredWhenDefault<ProbeAmount>))]
[JsonSerializable(typeof(JsonParityTests.IgnoredWhenDefault<ProbeCount>))]
[JsonSerializable(typeof(JsonParityTests.IgnoredWhenDefault<ProbeDate>))]
[JsonSerializable(typeof(JsonParityTests.IgnoredWhenDefault<ProbeFlag>))]
[JsonSerializable(typeof(JsonParityTests.IgnoredWhenDefault<ProbeId>))]
[JsonSerializable(typeof(JsonParityTests.IgnoredWhenDefault<ProbeLabel>))]
[JsonSerializable(typeof(JsonParityTests.IgnoredWhenDefault<ProbeMoment>))]
[JsonSerializable(typeof(JsonParityTests.IgnoredWhenDefault<ProbeName>))]
[JsonSerializable(typeof(JsonParityTests.IgnoredWhenDefault<ProbeRatio>))]
[JsonSerializable(typeof(JsonParityTests.IgnoredWhenDefault<ProbeTime>))]
[JsonSerializable(typeof(JsonParityTests.IgnoredWhenDefault<ProbeTimestamp>))]
[JsonSerializable(typeof(JsonParityTests.IgnoredWhenDefault<ProbeUri>))]
[JsonSerializable(typeof(JsonParityTests.IgnoredWhenDefault<ProbeWeekday>))]
[JsonSerializable(typeof(JsonParityTests.IgnoredWhenDefault<TimeOnly>))]
[JsonSerializable(typeof(JsonParityTests.IgnoredWhenDefault<Uri>))]
[JsonSerializable(typeof(JsonParityTests.IgnoredWhenDefault<bool>))]
[JsonSerializable(typeof(JsonParityTests.IgnoredWhenDefault<decimal>))]
[JsonSerializable(typeof(JsonParityTests.IgnoredWhenDefault<double>))]
[JsonSerializable(typeof(JsonParityTests.IgnoredWhenDefault<int>))]
[JsonSerializable(typeof(JsonParityTests.IgnoredWhenDefault<string>))]
[JsonSerializable(typeof(JsonParityTests.IgnoredWhenNull<DateOnly>))]
[JsonSerializable(typeof(JsonParityTests.IgnoredWhenNull<DateTime>))]
[JsonSerializable(typeof(JsonParityTests.IgnoredWhenNull<DateTimeOffset>))]
[JsonSerializable(typeof(JsonParityTests.IgnoredWhenNull<DayOfWeek>))]
[JsonSerializable(typeof(JsonParityTests.IgnoredWhenNull<Guid>))]
[JsonSerializable(typeof(JsonParityTests.IgnoredWhenNull<ParityClassCount>))]
[JsonSerializable(typeof(JsonParityTests.IgnoredWhenNull<ProbeAmount>))]
[JsonSerializable(typeof(JsonParityTests.IgnoredWhenNull<ProbeCount>))]
[JsonSerializable(typeof(JsonParityTests.IgnoredWhenNull<ProbeDate>))]
[JsonSerializable(typeof(JsonParityTests.IgnoredWhenNull<ProbeFlag>))]
[JsonSerializable(typeof(JsonParityTests.IgnoredWhenNull<ProbeId>))]
[JsonSerializable(typeof(JsonParityTests.IgnoredWhenNull<ProbeLabel>))]
[JsonSerializable(typeof(JsonParityTests.IgnoredWhenNull<ProbeMoment>))]
[JsonSerializable(typeof(JsonParityTests.IgnoredWhenNull<ProbeName>))]
[JsonSerializable(typeof(JsonParityTests.IgnoredWhenNull<ProbeRatio>))]
[JsonSerializable(typeof(JsonParityTests.IgnoredWhenNull<ProbeTime>))]
[JsonSerializable(typeof(JsonParityTests.IgnoredWhenNull<ProbeTimestamp>))]
[JsonSerializable(typeof(JsonParityTests.IgnoredWhenNull<ProbeUri>))]
[JsonSerializable(typeof(JsonParityTests.IgnoredWhenNull<ProbeWeekday>))]
[JsonSerializable(typeof(JsonParityTests.IgnoredWhenNull<TimeOnly>))]
[JsonSerializable(typeof(JsonParityTests.IgnoredWhenNull<Uri>))]
[JsonSerializable(typeof(JsonParityTests.IgnoredWhenNull<bool>))]
[JsonSerializable(typeof(JsonParityTests.IgnoredWhenNull<decimal>))]
[JsonSerializable(typeof(JsonParityTests.IgnoredWhenNull<double>))]
[JsonSerializable(typeof(JsonParityTests.IgnoredWhenNull<int>))]
[JsonSerializable(typeof(JsonParityTests.IgnoredWhenNull<string>))]
[JsonSerializable(typeof(JsonParityTests.Plain<DateOnly>))]
[JsonSerializable(typeof(JsonParityTests.Plain<DateTime>))]
[JsonSerializable(typeof(JsonParityTests.Plain<DateTimeOffset>))]
[JsonSerializable(typeof(JsonParityTests.Plain<DayOfWeek>))]
[JsonSerializable(typeof(JsonParityTests.Plain<Guid>))]
[JsonSerializable(typeof(JsonParityTests.Plain<ParityClassCount>))]
[JsonSerializable(typeof(JsonParityTests.Plain<ProbeAmount>))]
[JsonSerializable(typeof(JsonParityTests.Plain<ProbeCount>))]
[JsonSerializable(typeof(JsonParityTests.Plain<ProbeDate>))]
[JsonSerializable(typeof(JsonParityTests.Plain<ProbeFlag>))]
[JsonSerializable(typeof(JsonParityTests.Plain<ProbeId>))]
[JsonSerializable(typeof(JsonParityTests.Plain<ProbeLabel>))]
[JsonSerializable(typeof(JsonParityTests.Plain<ProbeMoment>))]
[JsonSerializable(typeof(JsonParityTests.Plain<ProbeName>))]
[JsonSerializable(typeof(JsonParityTests.Plain<ProbeRatio>))]
[JsonSerializable(typeof(JsonParityTests.Plain<ProbeTime>))]
[JsonSerializable(typeof(JsonParityTests.Plain<ProbeTimestamp>))]
[JsonSerializable(typeof(JsonParityTests.Plain<ProbeUri>))]
[JsonSerializable(typeof(JsonParityTests.Plain<ProbeWeekday>))]
[JsonSerializable(typeof(JsonParityTests.Plain<TimeOnly>))]
[JsonSerializable(typeof(JsonParityTests.Plain<Uri>))]
[JsonSerializable(typeof(JsonParityTests.Plain<bool>))]
[JsonSerializable(typeof(JsonParityTests.Plain<decimal>))]
[JsonSerializable(typeof(JsonParityTests.Plain<double>))]
[JsonSerializable(typeof(JsonParityTests.Plain<int>))]
[JsonSerializable(typeof(JsonParityTests.Plain<string>))]
[JsonSerializable(typeof(JsonParityTests.NumberOrText))]
internal sealed partial class Net11ParityJson : JsonSerializerContext;
#endif
