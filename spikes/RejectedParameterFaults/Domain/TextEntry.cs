using System.Globalization;

namespace RejectedParameterFaults;

/// <summary>
/// The stand-in for what the base package would add and the generators would put on a value object that
/// parses: its <c>Parse</c>, callable from a <see cref="Type"/> alone, with no <c>MakeGenericType</c>.
/// Written by hand on the value objects of this spike.
/// </summary>
public abstract class TextEntryAttribute : Attribute
{
    /// <summary>Whether the value object reads <paramref name="text"/>, and the refusal's message when it does not.</summary>
    public abstract bool Reads(string text, out string? refusal);
}

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct, Inherited = false)]
public sealed class TextEntryAttribute<TValueObject> : TextEntryAttribute where TValueObject : IParsable<TValueObject>
{
    public override bool Reads(string text, out string? refusal)
    {
        try
        {
            TValueObject.Parse(text, CultureInfo.InvariantCulture);
            refusal = null;
            return true;
        }
        catch (FormatException exception)
        {
            // The real one reads the fault the generated Parse attached, not the message.
            refusal = exception.Message;
            return false;
        }
    }
}
