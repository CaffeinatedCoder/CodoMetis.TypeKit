using System.ComponentModel;

namespace CodoMetis.TypeKit.CompilerServices;

/// <summary>
/// Put by CodoMetis.TypeKit.Generators on every value object it gives a <c>Parse</c>: that <c>Parse</c>,
/// callable from the value object's <see cref="Type"/> alone, also in a trimmed or Native AOT application,
/// and answering with the fault where the value object's <c>Create</c> refused the text.
/// </summary>
/// <remarks>
/// <para>
/// Run-time code that holds only a <see cref="Type"/> cannot call a static member of
/// <see cref="IParsable{TSelf}"/> without <see cref="Type.MakeGenericType"/>, which Native AOT cannot always
/// honour, and <see cref="GeneratedValueObjectAttribute.Accept{TResult}"/> hands over a type parameter that
/// is not constrained to it, since not every value object parses. This attribute's type argument is.
/// </para>
/// <para>
/// The ASP.NET Core satellite reads it to say why a route, query or header value was refused: binding calls
/// <c>TryParse</c>, which answers only <see langword="false"/>.
/// </para>
/// <para>
/// Nothing to write by hand, and nothing to call: read it as
/// <c>type.GetCustomAttribute&lt;GeneratedParsableAttribute&gt;()</c>.
/// </para>
/// </remarks>
[EditorBrowsable(EditorBrowsableState.Never)]
public abstract class GeneratedParsableAttribute : Attribute
{
    /// <summary>Only <see cref="GeneratedParsableAttribute{TValueObject}"/> derives from it.</summary>
    private protected GeneratedParsableAttribute()
    {
    }

    /// <summary>The value object type.</summary>
    public abstract Type ValueObjectType { get; }

    /// <summary>
    /// Whether the value object reads <paramref name="text"/>, as its <c>Parse</c> decides, and where it does
    /// not, the fault its <c>Create</c> refused the value with.
    /// </summary>
    /// <remarks>
    /// Text the wrapped type cannot read has no fault: both are <see langword="null"/> then, as they are for a
    /// value object that refuses nothing. Neither the answer nor an exception carries <paramref name="text"/>.
    /// An exception the value object's own <c>Create</c> throws is not caught.
    /// </remarks>
    /// <param name="text">The text.</param>
    /// <param name="provider">Culture-specific formatting information; <see langword="null"/> is the invariant culture, as binding uses.</param>
    /// <param name="fault">The fault, where <c>Create</c> refused the value.</param>
    /// <param name="faultText">What <paramref name="fault"/> prints, as every refusal's message names it.</param>
    /// <returns>Whether <c>Parse</c> accepts <paramref name="text"/>.</returns>
    public abstract bool Reads(string text, IFormatProvider? provider, out object? fault, out string? faultText);
}

/// <inheritdoc cref="GeneratedParsableAttribute"/>
/// <typeparam name="TValueObject">The value object type.</typeparam>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct, Inherited = false)]
[EditorBrowsable(EditorBrowsableState.Never)]
public sealed class GeneratedParsableAttribute<TValueObject> : GeneratedParsableAttribute
    where TValueObject : IParsable<TValueObject>
{
    /// <inheritdoc/>
    public override Type ValueObjectType => typeof(TValueObject);

    /// <inheritdoc/>
    public override bool Reads(string text, IFormatProvider? provider, out object? fault, out string? faultText)
    {
        ArgumentNullException.ThrowIfNull(text);

        fault = null;
        faultText = null;
        provider ??= System.Globalization.CultureInfo.InvariantCulture;

        // TryParse first: text the value object reads costs no exception, and neither does the answer below
        // when nothing is thrown on the way to it.
        if (TValueObject.TryParse(text, provider, out _)) return true;

        try
        {
            TValueObject.Parse(text, provider);
        }
        catch (FormatException refusal)
        {
            // The generated Parse throws two: GeneratedParsing.Unreadable, which has no fault, and
            // GeneratedFactories.OrFormatException, which carries the one Create answered.
            if (GeneratedFactories.RefusedWith(refusal) is { } refused) (fault, faultText) = refused;
        }

        return false;
    }
}
