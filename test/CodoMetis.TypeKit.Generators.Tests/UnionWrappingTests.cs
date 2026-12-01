#if NET11_0_OR_GREATER
using System.Text.Json;
using System.Text.Json.Serialization;
using CodoMetis.TypeKit.ClosedSets;
using CodoMetis.TypeKit.ValueObjects;

namespace CodoMetis.TypeKit.Generators.Tests.Net11;

// What a value object wraps, declared in this woven project at C# 15 (issue 223).

public sealed record UnionCat(string Name);

public sealed record UnionDog(int Age);

/// <summary>A union of two classes: both are written as objects, so it is written and not read without a classifier (KB-075).</summary>
public union UnionPet(UnionCat, UnionDog);

/// <summary>A union of a number and a text: each JSON token has one case, and a constructor of a string.</summary>
public union NumberOrText(int, string);

/// <summary>A closed hierarchy the serializer writes with a discriminator.</summary>
[JsonPolymorphic(InferClosedTypePolymorphism = true)]
public closed record UnionShape;

public sealed record UnionCircle(double Radius) : UnionShape;

public sealed record UnionSquare(double Side) : UnionShape;

/// <summary>A closed hierarchy without the attribute: written by its declared members, none, as an abstract class is.</summary>
public closed class PlainClosed;

public sealed class PlainClosedCase : PlainClosed
{
    public int Number { get; init; }
}

public enum PetFault { NoCase }

public readonly partial record struct PetId : IValue<UnionPet>;

/// <summary>A record class over the union, whose <c>From</c> refuses a null reference too.</summary>
public sealed partial record PetLabel : IValue<UnionPet>;

public readonly partial record struct NumberOrTextId : IValue<NumberOrText>;

public readonly partial record struct CheckedPet : IValidatedValue<CheckedPet, UnionPet, PetFault>
{
    public static Result<CheckedPet, PetFault> Create(UnionPet value) => value.Value is null ? Result.Error(PetFault.NoCase) : new CheckedPet(value);
}

public readonly partial record struct ShapeId : IValue<UnionShape>;

public readonly partial record struct PlainClosedId : IValue<PlainClosed>;

/// <summary>A closed set whose base class is closed: the set itself is sealed, as a set must be.</summary>
public closed class SuitBase;

public sealed partial class UnionSuit : SuitBase, IClosedSet<UnionSuit>
{
    public static readonly UnionSuit Hearts = new();
    public static readonly UnionSuit Spades = new();
}

/// <summary>A context that lists the value objects and what they wrap: a union and a closed hierarchy have no converter of their own.</summary>
[JsonSerializable(typeof(NumberOrTextId))]
[JsonSerializable(typeof(NumberOrText))]
[JsonSerializable(typeof(ShapeId))]
[JsonSerializable(typeof(UnionShape))]
internal sealed partial class UnionListedContext : JsonSerializerContext;

/// <summary>A context that lists the value objects alone.</summary>
[JsonSerializable(typeof(NumberOrTextId))]
[JsonSerializable(typeof(ShapeId))]
internal sealed partial class UnionUnlistedContext : JsonSerializerContext;

/// <summary>
/// A value object over a C# 15 union or a <c>closed</c> class is generated, and is its wrapped type on the wire, byte
/// for byte (issue 223). The value objects are declared in this project, so a refusal or a failure inside the generated
/// code fails its build on <c>net11.0</c>.
/// </summary>
public sealed class UnionWrappingTests
{
    public static TheoryData<NumberOrText> NumbersAndTexts => [new NumberOrText(5), new NumberOrText("a"), new NumberOrText("5")];

    [Theory]
    [MemberData(nameof(NumbersAndTexts))]
    public void A_union_is_written_as_the_union_writes_itself_and_read_back(NumberOrText value)
    {
        var written = JsonSerializer.Serialize(NumberOrTextId.From(value));

        written.ShouldBe(JsonSerializer.Serialize(value));
        JsonSerializer.Deserialize<NumberOrTextId>(written).Value.Value.ShouldBe(value.Value);
    }

    [Fact]
    public void A_union_of_two_objects_is_written_as_the_union_writes_itself()
    {
        UnionPet cat = new UnionCat("Tom");

        JsonSerializer.Serialize(PetId.From(cat)).ShouldBe(JsonSerializer.Serialize(cat));
        JsonSerializer.Serialize(PetLabel.From(cat)).ShouldBe(JsonSerializer.Serialize(cat));
        JsonSerializer.Serialize(CheckedPet.FromKnownGood(cat)).ShouldBe(JsonSerializer.Serialize(cat));
    }

    /// <summary>
    /// A union's <c>default</c> holds no case, and the serializer writes it as <c>null</c>, which no value object reads.
    /// <c>From</c> took it, so the value object was written as <c>null</c> and then refused to read what it wrote.
    /// </summary>
    [Fact]
    public void From_refuses_a_union_that_holds_no_case()
    {
        Should.Throw<ArgumentNullException>(() => PetId.From(default)).Message.ShouldStartWith("PetId wraps no null.");
        Should.Throw<ArgumentNullException>(() => PetLabel.From(default)).Message.ShouldStartWith("PetLabel wraps no null.");
        Should.Throw<ArgumentNullException>(() => NumberOrTextId.From(default)).Message.ShouldStartWith("NumberOrTextId wraps no null.");
    }

    /// <summary>A validated value object leaves a union without a case to its <c>Create</c>, as it leaves every value.</summary>
    [Fact]
    public void A_validated_value_object_asks_Create_about_a_union_that_holds_no_case() =>
        CheckedPet.TryFrom(default).IsNone().ShouldBeTrue();

    /// <summary>
    /// A union's constructor of a string makes its string case, and the generators took it for a way to parse: a value
    /// object over <c>union(int, string)</c> parsed <c>"5"</c> as the text <c>"5"</c>, written as <c>"5"</c> where
    /// <c>From(5)</c> writes <c>5</c>. A union defines no reading of text, so its value object has no <c>Parse</c>.
    /// </summary>
    [Theory]
    [InlineData(typeof(NumberOrTextId))]
    [InlineData(typeof(PetId))]
    [InlineData(typeof(CheckedPet))]
    public void A_value_object_over_a_union_does_not_parse(Type type) =>
        type.GetInterfaces().ShouldNotContain(implemented => implemented.IsGenericType && implemented.GetGenericTypeDefinition() == typeof(IParsable<>));

    [Fact]
    public void A_value_object_over_a_union_compares_as_the_union_does()
    {
        PetId.From(new UnionCat("Tom")).ShouldBe(PetId.From(new UnionCat("Tom")));
        PetId.From(new UnionCat("Tom")).GetHashCode().ShouldBe(PetId.From(new UnionCat("Tom")).GetHashCode());
        PetId.From(new UnionCat("Tom")).ShouldNotBe(PetId.From(new UnionDog(3)));
        NumberOrTextId.From(5).ShouldNotBe(NumberOrTextId.From("5"));
    }

    [Fact]
    public void A_value_object_over_a_union_prints_what_the_union_prints() =>
        NumberOrTextId.From(5).ToString().ShouldBe(new NumberOrText(5).ToString());

    [Fact]
    public void A_closed_hierarchy_is_written_with_its_discriminator_and_read_back()
    {
        UnionShape circle = new UnionCircle(2);
        var written = JsonSerializer.Serialize(ShapeId.From(circle));

        written.ShouldBe(JsonSerializer.Serialize(circle));
        JsonSerializer.Deserialize<ShapeId>(written).Value.ShouldBe(circle);
    }

    /// <summary>Without the attribute a closed class is an abstract class to the serializer, and its value object agrees.</summary>
    [Fact]
    public void A_closed_class_is_written_and_refused_as_the_serializer_writes_and_refuses_it()
    {
        PlainClosed value = new PlainClosedCase { Number = 4 };

        JsonSerializer.Serialize(PlainClosedId.From(value)).ShouldBe(JsonSerializer.Serialize(value));
        Should.Throw<NotSupportedException>(() => JsonSerializer.Deserialize<PlainClosed>("{}"));
        Should.Throw<NotSupportedException>(() => JsonSerializer.Deserialize<PlainClosedId>("{}"));
    }

    /// <summary>
    /// The value object builds what it wraps from a converter: one on the options, the type's own, or the serializer's
    /// built-in one. A union or a closed hierarchy has none, so a source-generated context, which Native AOT needs, lists
    /// it beside the value object (the smoke test's aot11 consumer publishes the same).
    /// </summary>
    [Fact]
    public void Through_a_context_that_lists_what_it_wraps_a_value_object_is_written_as_that()
    {
        var number = JsonSerializer.Serialize(NumberOrTextId.From(5), UnionListedContext.Default.NumberOrTextId);
        var text   = JsonSerializer.Serialize(NumberOrTextId.From("a"), UnionListedContext.Default.NumberOrTextId);
        var shape  = JsonSerializer.Serialize(ShapeId.From(new UnionCircle(2)), UnionListedContext.Default.ShapeId);

        number.ShouldBe(JsonSerializer.Serialize(new NumberOrText(5), UnionListedContext.Default.NumberOrText));
        text.ShouldBe(JsonSerializer.Serialize(new NumberOrText("a"), UnionListedContext.Default.NumberOrText));
        shape.ShouldBe(JsonSerializer.Serialize<UnionShape>(new UnionCircle(2), UnionListedContext.Default.UnionShape));
        JsonSerializer.Deserialize(text, UnionListedContext.Default.NumberOrTextId).Value.Value.ShouldBe("a");
        JsonSerializer.Deserialize(shape, UnionListedContext.Default.ShapeId).Value.ShouldBe(new UnionCircle(2));
    }

    /// <summary>Without it, the serializer names the type to list: no value object is written as anything else.</summary>
    [Fact]
    public void Through_a_context_that_does_not_list_what_it_wraps_the_serializer_names_it()
    {
        Should.Throw<NotSupportedException>(() => JsonSerializer.Serialize(NumberOrTextId.From(5), UnionUnlistedContext.Default.NumberOrTextId))
              .Message.ShouldContain($"metadata for type '{typeof(NumberOrText).FullName}' was not provided");
        Should.Throw<NotSupportedException>(() => JsonSerializer.Serialize(ShapeId.From(new UnionCircle(2)), UnionUnlistedContext.Default.ShapeId))
              .Message.ShouldContain($"metadata for type '{typeof(UnionShape).FullName}' was not provided");
    }

    [Fact]
    public void A_closed_set_over_a_closed_base_is_generated()
    {
        UnionSuit.Spades.Name.ShouldBe("Spades");
        UnionSuit.TryParse("Hearts", out var parsed).ShouldBeTrue();
        parsed.ShouldBeSameAs(UnionSuit.Hearts);
        JsonSerializer.Serialize(UnionSuit.Spades).ShouldBe("\"Spades\"");
    }
}
#endif
