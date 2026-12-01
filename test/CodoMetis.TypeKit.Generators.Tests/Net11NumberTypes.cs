#if NET11_0_OR_GREATER
using System.Numerics;
using CodoMetis.TypeKit.ValueObjects;

// The number types .NET 11 adds, wrapped (issue 212). They exist on net11.0 alone, so these value objects are in a
// namespace of their own, which GeneratedSurfaceTests holds to a snapshot of its own: the shared one stays the same
// on both targets.
namespace CodoMetis.TypeKit.Generators.Tests.Net11;

public readonly partial record struct Decimal32Amount : IValue<Decimal32>, IArithmetic<Decimal32Amount>;
public readonly partial record struct Decimal64Amount : IValue<Decimal64>, IArithmetic<Decimal64Amount>;
public readonly partial record struct Decimal128Amount : IValue<Decimal128>, IArithmetic<Decimal128Amount>;
public readonly partial record struct BFloat16Amount : IValue<BFloat16>, IArithmetic<BFloat16Amount>;

/// <summary>Without the operator interfaces: a value object over one of them gets no arithmetic unless it declares it.</summary>
public readonly partial record struct Decimal128Price : IValue<Decimal128>;

/// <summary>A record class over each family, the decimals and the binary float.</summary>
public sealed partial record Decimal64AmountClass : IValue<Decimal64>, IArithmetic<Decimal64AmountClass>;
public sealed partial record BFloat16AmountClass : IValue<BFloat16>, IArithmetic<BFloat16AmountClass>;

/// <summary>Validated: <c>Create</c> refuses a negative price and a NaN, and every entry point goes through it.</summary>
public readonly partial record struct Decimal128Quote : IValidatedValue<Decimal128Quote, Decimal128, string>
{
    public static Result<Decimal128Quote, string> Create(Decimal128 value) =>
        Decimal128.IsNaN(value) || Decimal128.IsNegative(value) ? Result.Error("a quote is a number and not negative") : new Decimal128Quote(value);
}
#endif
