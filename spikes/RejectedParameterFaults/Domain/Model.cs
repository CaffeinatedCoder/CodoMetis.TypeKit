using CodoMetis.TypeKit;
using CodoMetis.TypeKit.ValueObjects;

namespace RejectedParameterFaults;

public enum EmailFault { Blank, NoAt }

[TextEntry<Email>]
public readonly partial record struct Email : IValidatedValue<Email, string, EmailFault>
{
    public static Result<Email, EmailFault> Create(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return Result.Error(EmailFault.Blank);
        if (!value.Contains('@')) return Result.Error(EmailFault.NoAt);
        return new Email(value.Trim());
    }
}

public enum QuantityFault { NotPositive, TooMany }

[TextEntry<Quantity>]
public readonly partial record struct Quantity : IValidatedValue<Quantity, int, QuantityFault>
{
    public static Result<Quantity, QuantityFault> Create(int value) =>
        value <= 0 ? Result.Error(QuantityFault.NotPositive)
        : value > 100 ? Result.Error(QuantityFault.TooMany)
        : new Quantity(value);
}

[TextEntry<OrderId>]
public readonly partial record struct OrderId : IValue<Guid>;

public sealed record Signup(Email Email, string Name, Quantity Seats);
