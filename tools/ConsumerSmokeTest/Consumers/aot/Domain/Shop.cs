using CodoMetis.TypeKit;
using CodoMetis.TypeKit.ClosedSets;
using CodoMetis.TypeKit.ValueObjects;

namespace Shop;

// A closed set: its name in JSON, as a value and a dictionary key, a string enum in OpenAPI, and a
// text column in EF Core, a JSON column's included. The last member declares its name apart from its
// field, which the generators write out as a constant: nothing looks for the attribute at run time.
public sealed partial class OrderStatus : IClosedSet<OrderStatus>
{
    public static readonly OrderStatus Open = new();
    public static readonly OrderStatus Shipped = new();

    [MemberName("sent-back")]
    public static readonly OrderStatus Returned = new();
}

// A fault set: each member's kind gives its status, its description the problem's detail.
public sealed partial class AccountFault : IFaultSet<AccountFault>
{
    public static readonly AccountFault NotFound = new(FaultKind.NotFound, "The account does not exist.");
    public static readonly AccountFault EmailTaken = new(FaultKind.Conflict, null);

    private AccountFault(FaultKind kind, string? description) { Kind = kind; Description = description; }

    public FaultKind Kind { get; }
    public string? Description { get; }
}

// A rule behind a fault, nested, so its name is read after its nesting chain at run time.
public static class Billing
{
    public enum Rule { Reserved }
}

// One per JSON strategy: a reader method (Guid), the serializer's contract for a number, the
// fallback with a built-in converter (Uri, an enum), a string, and parsing through a TypeConverter.
// Quantity and Amount declare arithmetic, whose operators call the wrapped type's through a type parameter.
public readonly partial record struct OrderId : IValue<Guid>;
public readonly partial record struct Quantity : IValue<int>, System.Numerics.IAdditionOperators<Quantity, Quantity, Quantity>, System.Numerics.IMultiplyOperators<Quantity, int, Quantity>;
public readonly partial record struct Amount : IValue<decimal>, System.Numerics.IAdditionOperators<Amount, Amount, Amount>, System.Numerics.IMultiplyOperators<Amount, decimal, Amount>;
public readonly partial record struct Link : IValue<Uri>;
public readonly partial record struct Weekday : IValue<DayOfWeek>;
public readonly partial record struct Name : IValue<string>;
public readonly partial record struct Day : IValue<NodaTime.LocalDate>;
public readonly partial record struct Due : IValue<NodaTime.Instant>;
public readonly partial record struct ShipmentNo : IValue<int>;

// A class value object over a number, whose default is null where an int's is 0 (issue 324).
public sealed partial record Points : IValue<int>;

public enum CodeFault { Blank, NotUpperCase }

// A record class: EF's compiled model cannot write the sentinel of a struct that wraps a reference
// type (its default converts to null), so a string-backed value object on an entity is a class here.
public sealed partial record Code : IValidatedValue<Code, string, CodeFault>
{
    public static Result<Code, CodeFault> Create(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return Result.Error(CodeFault.Blank);
        if (value != value.ToUpperInvariant()) return Result.Error(CodeFault.NotUpperCase);
        return new Code(value);
    }
}

#if NET11_0_OR_GREATER
// C# 15, published on net11.0 only (issue 223): a value object over a union, written as the union writes itself, and
// one over a closed hierarchy the serializer writes with a discriminator.
public union NumberOrText(int, string);

public readonly partial record struct Ref : IValue<NumberOrText>;

// A union whose case is a value object or a closed set (issue 322): TypeKit's classifier says which token each takes.
// One names it, which also answers the source generator's SYSLIB1227; the other is read through the options.
[System.Text.Json.Serialization.JsonUnion(TypeClassifier = typeof(CodoMetis.TypeKit.ValueObjects.ValueObjectUnionClassifier))]
public union CodeOrNumber(Code, int);

#pragma warning disable SYSLIB1227
public union StatusOrNumber(OrderStatus, int);
#pragma warning restore SYSLIB1227

[System.Text.Json.Serialization.JsonPolymorphic(InferClosedTypePolymorphism = true)]
public closed record Figure;

public sealed record Disc(double Radius) : Figure;

public readonly partial record struct FigureId : IValue<Figure>;

// The number types .NET 11 adds (issue 212): a decimal that keeps its scale, with the arithmetic it declares, and a
// brain float. Neither is in the context: the generated converters use the serializer's own converters for them.
public readonly partial record struct UnitPrice : IValue<System.Numerics.Decimal128>, System.Numerics.IAdditionOperators<UnitPrice, UnitPrice, UnitPrice>;

public readonly partial record struct Signal : IValue<System.Numerics.BFloat16>;
#endif
