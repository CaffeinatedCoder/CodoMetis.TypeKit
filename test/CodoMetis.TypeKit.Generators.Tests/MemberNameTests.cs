using System.ComponentModel;
using System.Reflection;
using System.Text.Encodings.Web;
using System.Text.Json;
using CodoMetis.TypeKit.ClosedSets;
using CodoMetis.TypeKit.CompilerServices;
using CodoMetis.TypeKit.Generators.Probes;

namespace CodoMetis.TypeKit.Generators.Tests;

/// <summary>
/// A member's name declared with <c>[MemberName]</c>, apart from the field that declares it (issue 185,
/// decision 153; measured first in <c>spikes/ClosedSetExternalNames</c>). The declared name is the member's
/// one name: every generated way in and out carries it, and the field's own is read by none.
/// </summary>
public sealed class MemberNameTests
{
    private const string Awkward = "say \"hi\" \\ a/b?c=d&e \u00e9\u4e2d\ud83d\ude00 {0} {{x}}";

    [Fact]
    public void The_name_is_the_declared_one_and_the_field_s_where_none_is_declared()
    {
        ProbeNamed.All.Select(member => member.Name)
                  .ShouldBe(["Open", "in-progress", "shipped", "order.Cancelled", Awkward, "1", "class", "returned"]);

        ProbeNamed.InProgress.ToString().ShouldBe("in-progress");
        ProbeNamed.InProgress.QualifiedName.ShouldBe("ProbeNamed.in-progress");
        ProbeParcel.Status.Sent.QualifiedName.ShouldBe("ProbeParcel.Status.sent");

        typeof(ProbeNamed).GetCustomAttribute<GeneratedClosedSetAttribute>()!.Names.ShouldBe(ProbeNamed.All.Select(member => member.Name));
    }

    /// <summary>One member has one name: the field's is no second one, in any case, by any way in.</summary>
    [Fact]
    public void The_field_s_name_of_a_member_that_declares_one_is_read_by_nothing()
    {
        ProbeNamed.TryParse("InProgress", out _).ShouldBeFalse();
        ProbeNamed.TryParse("InProgress", ignoreCase: true, out _).ShouldBeFalse();
        ProbeNamed.TryParse("inprogress", ignoreCase: true, out _).ShouldBeFalse();
        Should.Throw<JsonException>(() => JsonSerializer.Deserialize<ProbeNamed>("\"InProgress\""));
        Should.Throw<JsonException>(() => JsonSerializer.Deserialize<Dictionary<ProbeNamed, int>>("{\"InProgress\":1}"));
        Should.Throw<FormatException>(() => TypeDescriptor.GetConverter(typeof(ProbeNamed)).ConvertFromInvariantString("InProgress"));

        var refusal = Should.Throw<FormatException>(() => ProbeNamed.Parse("InProgress"));
        refusal.Message.ShouldContain("ProbeNamed");
        refusal.Message.ShouldNotContain("InProgress");
    }

    [Fact]
    public void A_declared_name_is_read_ordinally_and_ignoring_case_when_asked()
    {
        ProbeNamed.TryParse("In-Progress", out _).ShouldBeFalse("names compare ordinally");
        ProbeNamed.TryParse("IN-PROGRESS", ignoreCase: true, out var found).ShouldBeTrue();
        ReferenceEquals(found, ProbeNamed.InProgress).ShouldBeTrue();
        ReferenceEquals(ProbeNamed.Parse("ORDER.cancelled", ignoreCase: true), ProbeNamed.Cancelled).ShouldBeTrue();
        ProbeNamed.TryParse("in-progress ", ignoreCase: true, out _).ShouldBeFalse("nothing is trimmed");
    }

    /// <summary>Match's parameters are C#, not data: they stay named after the fields, whatever the members are called.</summary>
    [Fact]
    public void Match_s_parameters_stay_named_after_the_fields()
    {
        typeof(ProbeNamed).GetMethod("Match")!.GetParameters().Select(parameter => parameter.Name)
                          .ShouldBe(["open", "inProgress", "shipped", "cancelled", "awkward", "one", "default", "sentBack"]);

        ProbeNamed.InProgress.Match(open: () => 0, inProgress: () => 1, shipped: () => 2, cancelled: () => 3, awkward: () => 4, one: () => 5, @default: () => 6, sentBack: () => 7)
                  .ShouldBe(1);
    }

    private static readonly Dictionary<string, Action<JsonSerializerOptions>> Sets = new()
    {
        ["declared names"] = EveryWayInAndOutCarriesTheName<ProbeNamed>,
        ["declared names, nested"] = EveryWayInAndOutCarriesTheName<ProbeParcel.Status>,
        ["declared names, a fault set"] = EveryWayInAndOutCarriesTheName<ProbeNamedFault>,
        ["no declared name"] = EveryWayInAndOutCarriesTheName<ProbeStatus>,
        ["no declared name, two files"] = EveryWayInAndOutCarriesTheName<ProbeSplit>,
        ["no declared name, nested"] = EveryWayInAndOutCarriesTheName<ProbeShipment.Status>,
        ["no declared name, keywords"] = EveryWayInAndOutCarriesTheName<ProbeKeyword>,
        ["no declared name, a fault set"] = EveryWayInAndOutCarriesTheName<ProbeOrderFault>,
    };

    private static readonly Dictionary<string, Func<JsonSerializerOptions>> Options = new()
    {
        ["the defaults"] = () => new JsonSerializerOptions(),
        ["the web defaults"] = () => new JsonSerializerOptions(JsonSerializerDefaults.Web),
        ["a relaxed encoder"] = () => new JsonSerializerOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping },
        ["indented, snake case"] = () => new JsonSerializerOptions { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower },
    };

    public static TheoryData<string, string> Cells =>
    [
        .. from set in Sets.Keys
           from options in Options.Keys
           select (set, options)
    ];

    /// <summary>
    /// Every member of every shape of set, through every generated way in and out, under each set of
    /// options: one name, the one <c>Name</c> answers, written as the serializer writes that string.
    /// </summary>
    [Theory]
    [MemberData(nameof(Cells))]
    public void Every_way_in_and_out_carries_the_one_name(string set, string options) =>
        Sets[set](Options[options]());

    private static void EveryWayInAndOutCarriesTheName<TSet>(JsonSerializerOptions options)
        where TSet : class, IClosedSet<TSet>, IParsable<TSet>
    {
        var names = typeof(TSet).GetCustomAttribute<GeneratedClosedSetAttribute>()!.Names;
        var converter = TypeDescriptor.GetConverter(typeof(TSet));

        TSet.All.Select(member => member.Name).ShouldBe(names);
        names.Distinct(StringComparer.OrdinalIgnoreCase).Count().ShouldBe(names.Count);

        foreach (var member in TSet.All)
        {
            var name = member.Name;

            member.ToString().ShouldBe(name);
            member.QualifiedName.ShouldEndWith("." + name);

            TSet.TryParse(name, out var parsed).ShouldBeTrue(name);
            ReferenceEquals(parsed, member).ShouldBeTrue(name);
            ReferenceEquals(TSet.Parse(name, null), member).ShouldBeTrue(name);
            TSet.TryParse(name, null, out var throughParsable).ShouldBeTrue(name);
            ReferenceEquals(throughParsable, member).ShouldBeTrue(name);

            var json = JsonSerializer.Serialize(member, options);
            json.ShouldBe(JsonSerializer.Serialize(name, options));
            ReferenceEquals(JsonSerializer.Deserialize<TSet>(json, options), member).ShouldBeTrue(name);

            var keyed = JsonSerializer.Serialize(new Dictionary<TSet, int> { [member] = 1 }, options);
            keyed.ShouldBe(JsonSerializer.Serialize(new Dictionary<string, int> { [name] = 1 }, options));
            ReferenceEquals(JsonSerializer.Deserialize<Dictionary<TSet, int>>(keyed, options)!.Keys.Single(), member).ShouldBeTrue(name);

            converter.ConvertToInvariantString(member).ShouldBe(name);
            ReferenceEquals(converter.ConvertFromInvariantString(name), member).ShouldBeTrue(name);
        }
    }

    /// <summary>A value object over the set is generated on the set's own parsing and JSON, so it carries the declared name too.</summary>
    [Fact]
    public void A_value_object_over_the_set_carries_the_declared_name()
    {
        var held = ProbeNamedHolder.From(ProbeNamed.InProgress);

        held.ToString().ShouldBe("in-progress");
        JsonSerializer.Serialize(held).ShouldBe("\"in-progress\"");
        JsonSerializer.Deserialize<ProbeNamedHolder>("\"in-progress\"").ShouldBe(held);
        ProbeNamedHolder.Parse("in-progress", null).ShouldBe(held);
        ProbeNamedHolder.TryParse("InProgress", null, out _).ShouldBeFalse();
    }

    /// <summary>The fault's bare and qualified names, which a problem and a validation error carry, follow the declared name.</summary>
    [Fact]
    public void A_fault_s_names_follow_the_declared_name()
    {
        ProbeNamedFault.NotFound.Name.ShouldBe("order.not-found");
        ProbeNamedFault.NotFound.QualifiedName.ShouldBe("ProbeNamedFault.order.not-found");
        ProbeNamedFault.Locked.QualifiedName.ShouldBe("ProbeNamedFault.Locked");
    }
}
