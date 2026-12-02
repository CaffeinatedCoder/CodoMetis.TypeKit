using System.Reflection;
using CodoMetis.TypeKit.Generators.Probes;
using CodoMetis.TypeKit.ValueObjects;

namespace CodoMetis.TypeKit.Generators.Tests;

/// <summary>
/// Declared in this project, which reaches CodoMetis.TypeKit.Generators only through the probes
/// library: being generated at all is the transitive-fabric check.
/// </summary>
public readonly partial record struct TestLocalId : IValue<int>;

/// <summary>
/// Reaches its marker through <see cref="IProbeIdentifier"/>, an interface of another assembly: the
/// fabric finds it in this compilation's index of derived types, whose chain runs through a type it
/// did not compile.
/// </summary>
public readonly partial record struct TestForeignIdentifier : IProbeIdentifier;

/// <summary>
/// The fabric reaches every value object it should. A type it skips compiles cleanly, and the
/// analyzer stays quiet because the generators are referenced, so only a test like this notices.
/// </summary>
public sealed class FabricTests
{
    public static TheoryData<Type> DeclaredValueObjects =>
        [.. ValueObjectDeclarations(typeof(ProbeId).Assembly), .. ValueObjectDeclarations(typeof(TestLocalId).Assembly)];

    /// <summary>The floor for the theory below, which would pass on an empty list.</summary>
    [Fact]
    public void The_declarations_are_discovered()
    {
        ValueObjectDeclarations(typeof(ProbeId).Assembly).Count().ShouldBeGreaterThanOrEqualTo(19);
        ValueObjectDeclarations(typeof(TestLocalId).Assembly).ShouldContain(typeof(TestLocalId));
    }

    [Theory]
    [MemberData(nameof(DeclaredValueObjects))]
    public void Every_declared_value_object_is_generated(Type type)
    {
        var marker     = type.GetInterfaces().Single(IsMarker);
        var plain      = marker.GetGenericTypeDefinition() == typeof(IValue<>);
        var underlying = plain ? marker.GetGenericArguments()[0] : marker.GetGenericArguments()[1];

        type.GetInterfaces().ShouldContain(typeof(IValueObject<,>).MakeGenericType(type, underlying));
        type.GetProperty("Value", BindingFlags.Public | BindingFlags.Instance).ShouldNotBeNull().PropertyType.ShouldBe(underlying);
        // By its signature: a value object may declare an overload of it, generic or by reference (#226).
        type.GetMethod(plain ? "From" : "TryFrom", 0, BindingFlags.Public | BindingFlags.Static, [underlying]).ShouldNotBeNull();
    }

    /// <summary>
    /// The declarations the fabric could plausibly miss are among those the theory above checks.
    /// They are checked by reflection only, so a fabric that skipped one fails that theory instead
    /// of breaking this project's build.
    /// </summary>
    [Theory]
    [InlineData(typeof(ProbeCustomerId), "a marker reached through another interface")]
    [InlineData(typeof(TestForeignIdentifier), "a marker reached through an interface of another assembly")]
    [InlineData(typeof(ProbeContainer.NestedId), "a nested type")]
    [InlineData(typeof(ProbeLabel), "a record class")]
    [InlineData(typeof(ProbeInternalId), "an internal type")]
    [InlineData(typeof(TestLocalId), "a project that references the generators only transitively")]
    public void The_edge_cases_are_covered(Type type, string edgeCase) =>
        DeclaredValueObjects.Select(row => row.Data).ShouldContain(type, edgeCase);

    /// <summary>A public extension class would not compile against an internal value object (CS0051).</summary>
    [Fact]
    public void An_internal_value_object_gets_an_internal_extension_class()
    {
        typeof(ProbeInternalIdExtensions).IsPublic.ShouldBeFalse();
        ProbeInternalId.From(4).GetValue().ShouldBe(4);
    }

    /// <summary>
    /// The extension class sits at namespace level, so it exists for a nested value object it can reach
    /// there, internal where the value object is less than public, and for no other (#360): a
    /// <c>protected internal</c> one is reached from its whole assembly and had none.
    /// </summary>
    [Theory]
    [InlineData("ProbeNestingPublicId", true, true)]
    [InlineData("ProbeNestingInternalId", true, false)]
    [InlineData("ProbeNestingProtectedInternalId", true, false)]
    [InlineData("ProbeNestingInnerDeepId", true, false)]
    [InlineData("ProbeNestingProtectedId", false, false)]
    [InlineData("ProbeNestingPrivateProtectedId", false, false)]
    [InlineData("ProbeNestingPrivateId", false, false)]
    public void A_nested_value_object_gets_the_extension_class_that_can_reach_it(string valueObject, bool generated, bool isPublic)
    {
        var extensions = typeof(ProbeNesting).Assembly.GetType($"{typeof(ProbeNesting).Namespace}.{valueObject}Extensions");

        (extensions is not null).ShouldBe(generated);
        if (extensions is null) return;

        extensions.IsPublic.ShouldBe(isPublic);
        extensions.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.DeclaredOnly).Select(method => method.Name).ShouldBe(["GetValue", "ValueOrNull"], ignoreOrder: true);
    }

    [Fact]
    public void A_protected_internal_nested_value_object_is_read_through_its_extension_class()
    {
        ProbeNesting.ProtectedInternalId.From(42).GetValue().ShouldBe(42);
        ((ProbeNesting.ProtectedInternalId?)null).ValueOrNull().ShouldBeNull();
        ProbeNesting.Inner.DeepId.From(7).GetValue().ShouldBe(7);
    }

    private static IEnumerable<Type> ValueObjectDeclarations(Assembly assembly) =>
        assembly.GetTypes().Where(type => type is { IsAbstract: false, IsInterface: false } && type.GetInterfaces().Any(IsMarker));

    private static bool IsMarker(Type type) =>
        type.IsGenericType && (type.GetGenericTypeDefinition() == typeof(IValue<>) || type.GetGenericTypeDefinition() == typeof(IValidatedValue<,,>));
}
