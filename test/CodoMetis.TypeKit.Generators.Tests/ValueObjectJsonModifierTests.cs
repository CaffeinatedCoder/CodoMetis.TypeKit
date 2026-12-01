using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using CodoMetis.TypeKit.Generators.Probes;
using CodoMetis.TypeKit.ValueObjects;

namespace CodoMetis.TypeKit.Generators.Tests;

// A class value object over each wrapped kind whose default is not null, beside ParityClassCount and the probes' structs.
public sealed partial record ParityClassId : IValue<Guid>;
public sealed partial record ParityClassAmount : IValue<decimal>;
public sealed partial record ParityClassRatio : IValue<double>;
public sealed partial record ParityClassFlag : IValue<bool>;
public sealed partial record ParityClassTimestamp : IValue<DateTime>;
public sealed partial record ParityClassDate : IValue<DateOnly>;
public sealed partial record ParityClassMoment : IValue<DateTimeOffset>;
public sealed partial record ParityClassTime : IValue<TimeOnly>;
public sealed partial record ParityClassWeekday : IValue<DayOfWeek>;

/// <summary>
/// Issue #324: under <see cref="JsonIgnoreCondition.WhenWritingDefault"/> a class value object over its wrapped type's
/// default was written where the wrapped type is left out, since the serializer compares the property with
/// <c>default</c>, null for a class, before it asks any converter. <see cref="ValueObjectJsonModifiers.WhenWritingDefault"/>
/// makes the comparison the wrapped type's. Every wrapped kind, a struct and a class value object, the wrapped default
/// and a value, the three ways to set the condition (the options, the property's attribute, and on .NET 11 the
/// declaring type's), under the reflection resolver and a source-generated context.
/// </summary>
public sealed partial class ValueObjectJsonModifierTests
{
    private static readonly Row[] Rows =
    [
        Make("int", "default", ProbeCount.From(0), ParityClassCount.From(0), 0),
        Make("int", "a value", ProbeCount.From(42), ParityClassCount.From(42), 42),
        Make("Guid", "default", ProbeId.From(Guid.Empty), ParityClassId.From(Guid.Empty), Guid.Empty),
        Make("Guid", "a value", ProbeId.From(Guid.Parse("0199a3f4-1c00-7000-8000-000000000001")), ParityClassId.From(Guid.Parse("0199a3f4-1c00-7000-8000-000000000001")), Guid.Parse("0199a3f4-1c00-7000-8000-000000000001")),
        Make("decimal", "default", ProbeAmount.From(0m), ParityClassAmount.From(0m), 0m),
        Make("decimal", "a value", ProbeAmount.From(1.50m), ParityClassAmount.From(1.50m), 1.50m),
        Make("double", "default", ProbeRatio.From(0.0), ParityClassRatio.From(0.0), 0.0),
        Make("double", "a value", ProbeRatio.From(0.25), ParityClassRatio.From(0.25), 0.25),
        Make("bool", "default", ProbeFlag.From(false), ParityClassFlag.From(false), false),
        Make("bool", "a value", ProbeFlag.From(true), ParityClassFlag.From(true), true),
        Make("DateTime", "default", ProbeTimestamp.From(default(DateTime)), ParityClassTimestamp.From(default(DateTime)), default(DateTime)),
        Make("DateTime", "a value", ProbeTimestamp.From(new DateTime(2026, 9, 27, 3, 4, 5, DateTimeKind.Utc)), ParityClassTimestamp.From(new DateTime(2026, 9, 27, 3, 4, 5, DateTimeKind.Utc)), new DateTime(2026, 9, 27, 3, 4, 5, DateTimeKind.Utc)),
        Make("DateOnly", "default", ProbeDate.From(default(DateOnly)), ParityClassDate.From(default(DateOnly)), default(DateOnly)),
        Make("DateOnly", "a value", ProbeDate.From(new DateOnly(2026, 9, 27)), ParityClassDate.From(new DateOnly(2026, 9, 27)), new DateOnly(2026, 9, 27)),
        Make("DateTimeOffset", "default", ProbeMoment.From(default(DateTimeOffset)), ParityClassMoment.From(default(DateTimeOffset)), default(DateTimeOffset)),
        Make("DateTimeOffset", "a value", ProbeMoment.From(new DateTimeOffset(2026, 9, 27, 3, 4, 5, TimeSpan.FromHours(2))), ParityClassMoment.From(new DateTimeOffset(2026, 9, 27, 3, 4, 5, TimeSpan.FromHours(2))), new DateTimeOffset(2026, 9, 27, 3, 4, 5, TimeSpan.FromHours(2))),
        Make("TimeOnly", "default", ProbeTime.From(default(TimeOnly)), ParityClassTime.From(default(TimeOnly)), default(TimeOnly)),
        Make("TimeOnly", "a value", ProbeTime.From(new TimeOnly(3, 4, 5)), ParityClassTime.From(new TimeOnly(3, 4, 5)), new TimeOnly(3, 4, 5)),
        Make("enum", "default", ProbeWeekday.From(DayOfWeek.Sunday), ParityClassWeekday.From(DayOfWeek.Sunday), DayOfWeek.Sunday),
        Make("enum", "a value", ProbeWeekday.From(DayOfWeek.Monday), ParityClassWeekday.From(DayOfWeek.Monday), DayOfWeek.Monday),
        Make("string", "default", ProbeName.From(""), ProbeLabel.From(""), ""),
        Make("string", "a value", ProbeName.From("Ab c"), ProbeLabel.From("Ab c"), "Ab c"),
    ];

    private static readonly string[] Ways =
    [
        "the options",
        "the property's attribute",
#if NET11_0_OR_GREATER
        "the type's attribute",
#endif
    ];

    private static readonly string[] Resolvers = ["reflection", "source-generated context"];

    [Fact]
    public void With_the_modifier_a_value_object_is_left_out_where_its_wrapped_value_is()
    {
        var failures = new List<string>();

        foreach (var row in Rows)
        foreach (var way in Ways)
        foreach (var resolver in Resolvers)
        {
            var options = Options(way, resolver, modifier: true);
            var cell = $"{row.Kind}, {row.Label}, set by {way}, {resolver}";
            var raw = Written(way, row.Raw, row.RawType, options);

            foreach (var (shape, value, type) in new[] { ("struct", row.Struct, row.Struct.GetType()), ("class", row.Class, row.Class.GetType()) })
            {
                var written = Written(way, value, type, options);
                if (written != raw) failures.Add($"{cell}, a {shape} value object: written {written}, the wrapped type {raw}");
            }

            if (row.Label == "default" && row.Kind != "string" && raw != "{}") failures.Add($"{cell}: the wrapped default is written, {raw}, so the condition is not in force");
        }

        failures.ShouldBeEmpty();
    }

    /// <summary>
    /// Without the modifier the serializer's own comparison stands: a struct value object agrees with its wrapped
    /// type, and a class value object over the wrapped default is written. The documents say so (docs/json.md).
    /// </summary>
    [Fact]
    public void Without_it_a_class_value_object_over_the_wrapped_default_is_written()
    {
        foreach (var row in Rows)
        foreach (var way in Ways)
        foreach (var resolver in Resolvers)
        {
            var options = Options(way, resolver, modifier: false);
            var cell = $"{row.Kind}, {row.Label}, set by {way}, {resolver}";
            var raw = Written(way, row.Raw, row.RawType, options);

            Written(way, row.Struct, row.Struct.GetType(), options).ShouldBe(raw, cell);

            var leftOutByTheWrappedType = row.Label == "default" && row.Kind != "string";
            Written(way, row.Class, row.Class.GetType(), options).ShouldBe(leftOutByTheWrappedType ? $"{{\"Item\":{Json(row.Class, row.Class.GetType())}}}" : raw, cell);
        }
    }

    [Fact]
    public void A_ShouldSerialize_already_set_is_kept()
    {
        var resolver = new DefaultJsonTypeInfoResolver()
            .WithAddedModifier(typeInfo =>
            {
                foreach (var property in typeInfo.Properties) property.ShouldSerialize = static (_, _) => false;
            })
            .WithAddedModifier(ValueObjectJsonModifiers.WhenWritingDefault);
        var options = new JsonSerializerOptions { TypeInfoResolver = resolver };

        JsonSerializer.Serialize(new PropertyHolder<ParityClassCount> { Item = ParityClassCount.From(1) }, options).ShouldBe("{}");
    }

    [Fact]
    public void A_null_type_info_is_refused() =>
        Should.Throw<ArgumentNullException>(() => ValueObjectJsonModifiers.WhenWritingDefault(null!)).ParamName.ShouldBe("typeInfo");

    private static JsonSerializerOptions Options(string way, string resolver, bool modifier)
    {
        IJsonTypeInfoResolver chosen = resolver == "reflection" ? new DefaultJsonTypeInfoResolver() : ModifierJson.Default;
        return new JsonSerializerOptions
        {
            TypeInfoResolver = modifier ? chosen.WithAddedModifier(ValueObjectJsonModifiers.WhenWritingDefault) : chosen,
            DefaultIgnoreCondition = way == "the options" ? JsonIgnoreCondition.WhenWritingDefault : JsonIgnoreCondition.Never,
        };
    }

    private static string Written(string way, object value, Type type, JsonSerializerOptions options)
    {
        var holder = way switch
        {
            "the options" => typeof(OptionsHolder<>),
            "the property's attribute" => typeof(PropertyHolder<>),
#if NET11_0_OR_GREATER
            "the type's attribute" => typeof(TypeHolder<>),
#endif
            _ => throw new ArgumentOutOfRangeException(nameof(way), way, null),
        };
        var closed = holder.MakeGenericType(type);
        var instance = Activator.CreateInstance(closed)!;
        closed.GetProperty("Item")!.SetValue(instance, value);

        try
        {
            return JsonSerializer.Serialize(instance, closed, options);
        }
        catch (Exception exception)
        {
            return $"!{exception.GetType().Name}";
        }
    }

    private static string Json(object value, Type type) => JsonSerializer.Serialize(value, type, new JsonSerializerOptions { TypeInfoResolver = new DefaultJsonTypeInfoResolver() });

    private static Row Make<TStruct, TClass, T>(string kind, string label, TStruct structValue, TClass classValue, T raw)
        where TStruct : IValueObject<TStruct, T>
        where TClass : IValueObject<TClass, T>
        where T : notnull =>
        new(kind, label, structValue, classValue, raw, typeof(T));

    private sealed record Row(string Kind, string Label, object Struct, object Class, object Raw, Type RawType);

    public sealed class OptionsHolder<T>
    {
        public T? Item { get; set; }
    }

    public sealed class PropertyHolder<T>
    {
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public T? Item { get; set; }
    }

#if NET11_0_OR_GREATER
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public sealed class TypeHolder<T>
    {
        public T? Item { get; set; }
    }
#endif
}

[JsonSerializable(typeof(ValueObjectJsonModifierTests.OptionsHolder<DateOnly>))]
[JsonSerializable(typeof(ValueObjectJsonModifierTests.OptionsHolder<DateTime>))]
[JsonSerializable(typeof(ValueObjectJsonModifierTests.OptionsHolder<DateTimeOffset>))]
[JsonSerializable(typeof(ValueObjectJsonModifierTests.OptionsHolder<DayOfWeek>))]
[JsonSerializable(typeof(ValueObjectJsonModifierTests.OptionsHolder<Guid>))]
[JsonSerializable(typeof(ValueObjectJsonModifierTests.OptionsHolder<ParityClassAmount>))]
[JsonSerializable(typeof(ValueObjectJsonModifierTests.OptionsHolder<ParityClassCount>))]
[JsonSerializable(typeof(ValueObjectJsonModifierTests.OptionsHolder<ParityClassDate>))]
[JsonSerializable(typeof(ValueObjectJsonModifierTests.OptionsHolder<ParityClassFlag>))]
[JsonSerializable(typeof(ValueObjectJsonModifierTests.OptionsHolder<ParityClassId>))]
[JsonSerializable(typeof(ValueObjectJsonModifierTests.OptionsHolder<ParityClassMoment>))]
[JsonSerializable(typeof(ValueObjectJsonModifierTests.OptionsHolder<ParityClassRatio>))]
[JsonSerializable(typeof(ValueObjectJsonModifierTests.OptionsHolder<ParityClassTime>))]
[JsonSerializable(typeof(ValueObjectJsonModifierTests.OptionsHolder<ParityClassTimestamp>))]
[JsonSerializable(typeof(ValueObjectJsonModifierTests.OptionsHolder<ParityClassWeekday>))]
[JsonSerializable(typeof(ValueObjectJsonModifierTests.OptionsHolder<ProbeAmount>))]
[JsonSerializable(typeof(ValueObjectJsonModifierTests.OptionsHolder<ProbeCount>))]
[JsonSerializable(typeof(ValueObjectJsonModifierTests.OptionsHolder<ProbeDate>))]
[JsonSerializable(typeof(ValueObjectJsonModifierTests.OptionsHolder<ProbeFlag>))]
[JsonSerializable(typeof(ValueObjectJsonModifierTests.OptionsHolder<ProbeId>))]
[JsonSerializable(typeof(ValueObjectJsonModifierTests.OptionsHolder<ProbeLabel>))]
[JsonSerializable(typeof(ValueObjectJsonModifierTests.OptionsHolder<ProbeMoment>))]
[JsonSerializable(typeof(ValueObjectJsonModifierTests.OptionsHolder<ProbeName>))]
[JsonSerializable(typeof(ValueObjectJsonModifierTests.OptionsHolder<ProbeRatio>))]
[JsonSerializable(typeof(ValueObjectJsonModifierTests.OptionsHolder<ProbeTime>))]
[JsonSerializable(typeof(ValueObjectJsonModifierTests.OptionsHolder<ProbeTimestamp>))]
[JsonSerializable(typeof(ValueObjectJsonModifierTests.OptionsHolder<ProbeWeekday>))]
[JsonSerializable(typeof(ValueObjectJsonModifierTests.OptionsHolder<TimeOnly>))]
[JsonSerializable(typeof(ValueObjectJsonModifierTests.OptionsHolder<bool>))]
[JsonSerializable(typeof(ValueObjectJsonModifierTests.OptionsHolder<decimal>))]
[JsonSerializable(typeof(ValueObjectJsonModifierTests.OptionsHolder<double>))]
[JsonSerializable(typeof(ValueObjectJsonModifierTests.OptionsHolder<int>))]
[JsonSerializable(typeof(ValueObjectJsonModifierTests.OptionsHolder<string>))]
[JsonSerializable(typeof(ValueObjectJsonModifierTests.PropertyHolder<DateOnly>))]
[JsonSerializable(typeof(ValueObjectJsonModifierTests.PropertyHolder<DateTime>))]
[JsonSerializable(typeof(ValueObjectJsonModifierTests.PropertyHolder<DateTimeOffset>))]
[JsonSerializable(typeof(ValueObjectJsonModifierTests.PropertyHolder<DayOfWeek>))]
[JsonSerializable(typeof(ValueObjectJsonModifierTests.PropertyHolder<Guid>))]
[JsonSerializable(typeof(ValueObjectJsonModifierTests.PropertyHolder<ParityClassAmount>))]
[JsonSerializable(typeof(ValueObjectJsonModifierTests.PropertyHolder<ParityClassCount>))]
[JsonSerializable(typeof(ValueObjectJsonModifierTests.PropertyHolder<ParityClassDate>))]
[JsonSerializable(typeof(ValueObjectJsonModifierTests.PropertyHolder<ParityClassFlag>))]
[JsonSerializable(typeof(ValueObjectJsonModifierTests.PropertyHolder<ParityClassId>))]
[JsonSerializable(typeof(ValueObjectJsonModifierTests.PropertyHolder<ParityClassMoment>))]
[JsonSerializable(typeof(ValueObjectJsonModifierTests.PropertyHolder<ParityClassRatio>))]
[JsonSerializable(typeof(ValueObjectJsonModifierTests.PropertyHolder<ParityClassTime>))]
[JsonSerializable(typeof(ValueObjectJsonModifierTests.PropertyHolder<ParityClassTimestamp>))]
[JsonSerializable(typeof(ValueObjectJsonModifierTests.PropertyHolder<ParityClassWeekday>))]
[JsonSerializable(typeof(ValueObjectJsonModifierTests.PropertyHolder<ProbeAmount>))]
[JsonSerializable(typeof(ValueObjectJsonModifierTests.PropertyHolder<ProbeCount>))]
[JsonSerializable(typeof(ValueObjectJsonModifierTests.PropertyHolder<ProbeDate>))]
[JsonSerializable(typeof(ValueObjectJsonModifierTests.PropertyHolder<ProbeFlag>))]
[JsonSerializable(typeof(ValueObjectJsonModifierTests.PropertyHolder<ProbeId>))]
[JsonSerializable(typeof(ValueObjectJsonModifierTests.PropertyHolder<ProbeLabel>))]
[JsonSerializable(typeof(ValueObjectJsonModifierTests.PropertyHolder<ProbeMoment>))]
[JsonSerializable(typeof(ValueObjectJsonModifierTests.PropertyHolder<ProbeName>))]
[JsonSerializable(typeof(ValueObjectJsonModifierTests.PropertyHolder<ProbeRatio>))]
[JsonSerializable(typeof(ValueObjectJsonModifierTests.PropertyHolder<ProbeTime>))]
[JsonSerializable(typeof(ValueObjectJsonModifierTests.PropertyHolder<ProbeTimestamp>))]
[JsonSerializable(typeof(ValueObjectJsonModifierTests.PropertyHolder<ProbeWeekday>))]
[JsonSerializable(typeof(ValueObjectJsonModifierTests.PropertyHolder<TimeOnly>))]
[JsonSerializable(typeof(ValueObjectJsonModifierTests.PropertyHolder<bool>))]
[JsonSerializable(typeof(ValueObjectJsonModifierTests.PropertyHolder<decimal>))]
[JsonSerializable(typeof(ValueObjectJsonModifierTests.PropertyHolder<double>))]
[JsonSerializable(typeof(ValueObjectJsonModifierTests.PropertyHolder<int>))]
[JsonSerializable(typeof(ValueObjectJsonModifierTests.PropertyHolder<string>))]
#if NET11_0_OR_GREATER
[JsonSerializable(typeof(ValueObjectJsonModifierTests.TypeHolder<DateOnly>))]
[JsonSerializable(typeof(ValueObjectJsonModifierTests.TypeHolder<DateTime>))]
[JsonSerializable(typeof(ValueObjectJsonModifierTests.TypeHolder<DateTimeOffset>))]
[JsonSerializable(typeof(ValueObjectJsonModifierTests.TypeHolder<DayOfWeek>))]
[JsonSerializable(typeof(ValueObjectJsonModifierTests.TypeHolder<Guid>))]
[JsonSerializable(typeof(ValueObjectJsonModifierTests.TypeHolder<ParityClassAmount>))]
[JsonSerializable(typeof(ValueObjectJsonModifierTests.TypeHolder<ParityClassCount>))]
[JsonSerializable(typeof(ValueObjectJsonModifierTests.TypeHolder<ParityClassDate>))]
[JsonSerializable(typeof(ValueObjectJsonModifierTests.TypeHolder<ParityClassFlag>))]
[JsonSerializable(typeof(ValueObjectJsonModifierTests.TypeHolder<ParityClassId>))]
[JsonSerializable(typeof(ValueObjectJsonModifierTests.TypeHolder<ParityClassMoment>))]
[JsonSerializable(typeof(ValueObjectJsonModifierTests.TypeHolder<ParityClassRatio>))]
[JsonSerializable(typeof(ValueObjectJsonModifierTests.TypeHolder<ParityClassTime>))]
[JsonSerializable(typeof(ValueObjectJsonModifierTests.TypeHolder<ParityClassTimestamp>))]
[JsonSerializable(typeof(ValueObjectJsonModifierTests.TypeHolder<ParityClassWeekday>))]
[JsonSerializable(typeof(ValueObjectJsonModifierTests.TypeHolder<ProbeAmount>))]
[JsonSerializable(typeof(ValueObjectJsonModifierTests.TypeHolder<ProbeCount>))]
[JsonSerializable(typeof(ValueObjectJsonModifierTests.TypeHolder<ProbeDate>))]
[JsonSerializable(typeof(ValueObjectJsonModifierTests.TypeHolder<ProbeFlag>))]
[JsonSerializable(typeof(ValueObjectJsonModifierTests.TypeHolder<ProbeId>))]
[JsonSerializable(typeof(ValueObjectJsonModifierTests.TypeHolder<ProbeLabel>))]
[JsonSerializable(typeof(ValueObjectJsonModifierTests.TypeHolder<ProbeMoment>))]
[JsonSerializable(typeof(ValueObjectJsonModifierTests.TypeHolder<ProbeName>))]
[JsonSerializable(typeof(ValueObjectJsonModifierTests.TypeHolder<ProbeRatio>))]
[JsonSerializable(typeof(ValueObjectJsonModifierTests.TypeHolder<ProbeTime>))]
[JsonSerializable(typeof(ValueObjectJsonModifierTests.TypeHolder<ProbeTimestamp>))]
[JsonSerializable(typeof(ValueObjectJsonModifierTests.TypeHolder<ProbeWeekday>))]
[JsonSerializable(typeof(ValueObjectJsonModifierTests.TypeHolder<TimeOnly>))]
[JsonSerializable(typeof(ValueObjectJsonModifierTests.TypeHolder<bool>))]
[JsonSerializable(typeof(ValueObjectJsonModifierTests.TypeHolder<decimal>))]
[JsonSerializable(typeof(ValueObjectJsonModifierTests.TypeHolder<double>))]
[JsonSerializable(typeof(ValueObjectJsonModifierTests.TypeHolder<int>))]
[JsonSerializable(typeof(ValueObjectJsonModifierTests.TypeHolder<string>))]
#endif
internal sealed partial class ModifierJson : JsonSerializerContext;
