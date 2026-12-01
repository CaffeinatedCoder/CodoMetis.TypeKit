#if NET11_0_OR_GREATER
using CodoMetis.TypeKit.Testing;
using CodoMetis.TypeKit.ValueObjects;

namespace CodoMetis.TypeKit.Generators.Tests.Net11;

public sealed record SlugBlank;

public sealed record SlugTooLong(int Length);

/// <summary>A validated value object's error type as a C# 15 union, declared in this woven project (issue 210).</summary>
public union SlugFault(SlugBlank, SlugTooLong);

public readonly partial record struct Slug : IValidatedValue<Slug, string, SlugFault>
{
    public static Result<Slug, SlugFault> Create(string value) =>
        value.Length == 0 ? Result.Error<SlugFault>(new SlugBlank())
      : value.Length > 8 ? Result.Error<SlugFault>(new SlugTooLong(value.Length))
      : new Slug(value);
}

/// <summary>
/// A woven <c>net11.0</c> project asserts on the case of a union error with the Testing package's
/// <c>ShouldBeCase&lt;TCase&gt;()</c>, with no match of its own (issue 210), and a validated value object's error may be a
/// union: <c>TryFrom</c> and <c>FromKnownGood</c> derive from its <c>Create</c> as from any other.
/// </summary>
public sealed class UnionFaultTests
{
    [Fact]
    public void The_case_of_a_union_error_is_asserted_without_a_match()
    {
        Slug.Create("").ShouldBeError().ShouldBeCase<SlugBlank>();
        Slug.Create("much-too-long").ShouldBeError().ShouldBeCase<SlugTooLong>().Length.ShouldBe(13);
    }

    [Fact]
    public void The_other_entry_points_derive_from_Create()
    {
        Slug.TryFrom("").IsNone().ShouldBeTrue();
        Slug.TryFrom("ok").ShouldBeSome().Value.ShouldBe("ok");
        Should.Throw<InvalidOperationException>(() => Slug.FromKnownGood("much-too-long"));
    }

    /// <summary>
    /// Each generated refusal names the case that refused the value, as it names an enum fault's member: a union
    /// declares no <c>ToString()</c>, so the message named <c>SlugFault</c> and never the case (#331).
    /// </summary>
    [Fact]
    public void A_refusal_names_the_case_of_the_union_error()
    {
        Should.Throw<InvalidOperationException>(() => Slug.FromKnownGood("much-too-long"))
              .Message.ShouldStartWith("Slug refused \"much-too-long\", which the call site declared known-good (SlugTooLong { Length = 13 }).");
        Should.Throw<FormatException>(() => Slug.Parse("much-too-long", null))
              .Message.ShouldStartWith("Slug refused the input (SlugTooLong { Length = 13 }).");
        Should.Throw<System.Text.Json.JsonException>(() => System.Text.Json.JsonSerializer.Deserialize<Slug>("\"\""))
              .Message.ShouldStartWith("Slug refused the JSON value (SlugBlank { }).");
    }
}
#endif
