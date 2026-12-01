#if NET11_0_OR_GREATER
using System.Runtime.CompilerServices;
using System.Text.Json;
using CodoMetis.TypeKit.CompilerServices;

namespace CodoMetis.TypeKit.Tests;

/// <summary>
/// A refusal names the case a union fault holds, not the union (#331): a C# 15 union declares no
/// <c>ToString()</c>, so <c>({fault})</c> printed its type's name where an enum fault prints its member.
/// Tested without a generator and without the <c>union</c> keyword, through <see cref="IUnion"/> as the
/// compiler implements it; the woven and the declared forms are <c>UnionFaultTests</c> in the Generators tests.
/// </summary>
/// <remarks>
/// The input class is what a fault is: no union, a union as a struct and as a class, one holding an enum
/// member, a record, another union or no case, and one with a <c>ToString()</c> of its own, each through
/// every refusal that prints a fault.
/// </remarks>
public sealed class UnionFaultTextTests
{
    public enum Fault { TooLong }

    public sealed record TooShort(int Length);

    /// <summary>A union as the compiler writes one: a struct that implements <see cref="IUnion"/> and prints as <see cref="ValueType"/> does.</summary>
    public readonly struct StructUnion(object? value) : IUnion
    {
        public object? Value { get; } = value;
    }

    /// <summary>A union written by hand as a class, which prints as <see cref="object"/> does.</summary>
    public sealed class ClassUnion(object? value) : IUnion
    {
        public object? Value { get; } = value;
    }

    /// <summary>A union whose author wrote what it prints: that is kept, the case is not read.</summary>
    public readonly struct MaskedUnion(object? value) : IUnion
    {
        public object? Value { get; } = value;

        public override string ToString() => "masked";
    }

    private readonly record struct Code;

    public static TheoryData<string, object, string> Faults() => new()
    {
        { "no union, an enum member", Fault.TooLong, "TooLong" },
        { "no union, a record", new TooShort(2), "TooShort { Length = 2 }" },
        { "a struct union of an enum member", new StructUnion(Fault.TooLong), "TooLong" },
        { "a struct union of a record", new StructUnion(new TooShort(2)), "TooShort { Length = 2 }" },
        { "a class union of a record", new ClassUnion(new TooShort(2)), "TooShort { Length = 2 }" },
        { "a union of a union", new StructUnion(new ClassUnion(new StructUnion(Fault.TooLong))), "TooLong" },
        { "a union of a union that prints itself", new StructUnion(new MaskedUnion(Fault.TooLong)), "masked" },
        { "a union that prints itself", new MaskedUnion(new TooShort(2)), "masked" },
        { "a union that holds no case", new StructUnion(null), typeof(StructUnion).ToString() },
        { "a union of a string", new StructUnion("too long"), "too long" },
    };

    [Theory]
    [MemberData(nameof(Faults))]
    public void Every_refusal_prints_the_case_a_union_fault_holds(string shape, object fault, string printed)
    {
        _ = shape;

        // Each factory is generic in the fault, so the fault is given as its own type, not as object.
        var messages = (string[])typeof(UnionFaultTextTests).GetMethod(nameof(Refusals), System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!
                                                            .MakeGenericMethod(fault.GetType()).Invoke(null, [fault])!;

        messages.Length.ShouldBe(4);
        messages[0].ShouldStartWith($"Code refused the JSON value ({printed}).");
        messages[1].ShouldStartWith($"Code refused the input ({printed}).");
        messages[2].ShouldStartWith($"Code refused request.Code, which the call site declared known-good ({printed}).");
        messages[3].ShouldStartWith($"Code refused a value the call site declared known-good ({printed}).");
    }

    private static string[] Refusals<TFault>(TFault fault) where TFault : notnull =>
    [
        Should.Throw<JsonException>(() => GeneratedFactories.OrJsonException(Result<Code, TFault>.Error(fault))).Message,
        Should.Throw<FormatException>(() => GeneratedFactories.OrFormatException(Result<Code, TFault>.Error(fault))).Message,
        Should.Throw<InvalidOperationException>(() => GeneratedFactories.OrInvalidOperationException(Result<Code, TFault>.Error(fault), "request.Code")).Message,
        Should.Throw<InvalidOperationException>(() => GeneratedFactories.OrInvalidOperationException(Result<Code, TFault>.Error(fault), null)).Message,
    ];
}
#endif
