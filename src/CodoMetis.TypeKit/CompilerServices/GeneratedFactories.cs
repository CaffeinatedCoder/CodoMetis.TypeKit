using System.ComponentModel;
using System.Text.Json;

namespace CodoMetis.TypeKit.CompilerServices;

/// <summary>
/// The refusals behind the generated factories of a validated value object. Each applies
/// <c>Create</c>, like every other way in, and turns a refusal into the exception its entry point is
/// expected to throw: a JSON read a <see cref="JsonException"/>, parsing a
/// <see cref="FormatException"/>, <c>FromKnownGood</c> an <see cref="InvalidOperationException"/>.
/// </summary>
/// <remarks>
/// <para>
/// The refused value never appears in a message: it is input, and input can be a secret. The fault
/// does, so the caller learns which rule refused it, and a link to the README's explanation of the
/// refusal ends it.
/// </para>
/// <para>
/// It lives in ordinary C#, so the generated code stays a single call and the messages can be tested
/// without a generator. Nothing to call by hand.
/// </para>
/// </remarks>
[EditorBrowsable(EditorBrowsableState.Never)]
public static class GeneratedFactories
{
    /// <summary>Unwraps what <c>Create</c> accepted from JSON, or throws the exception a JSON read reports.</summary>
    /// <param name="result">What the value object's <c>Create</c> returned.</param>
    /// <typeparam name="TValueObject">The value object type.</typeparam>
    /// <typeparam name="TFault">The fault type.</typeparam>
    /// <returns>The value object.</returns>
    /// <exception cref="JsonException">The value object refused the value.</exception>
    public static TValueObject OrJsonException<TValueObject, TFault>(Result<TValueObject, TFault> result)
        where TValueObject : notnull
        where TFault : notnull
    {
        if (result.TryGetValue(out var value, out var fault)) return value;

        throw new JsonException($"{typeof(TValueObject).Name} refused the JSON value ({FaultText.Of(fault)}).{Refusals.RefusedValue}");
    }

    /// <summary>Unwraps what <c>Create</c> accepted from text, or throws the exception parsing reports.</summary>
    /// <param name="result">What the value object's <c>Create</c> returned.</param>
    /// <typeparam name="TValueObject">The value object type.</typeparam>
    /// <typeparam name="TFault">The fault type.</typeparam>
    /// <returns>The value object.</returns>
    /// <exception cref="FormatException">The value object refused the value.</exception>
    public static TValueObject OrFormatException<TValueObject, TFault>(Result<TValueObject, TFault> result)
        where TValueObject : notnull
        where TFault : notnull
    {
        if (result.TryGetValue(out var value, out var fault)) return value;

        var text = FaultText.Of(fault);

        // The fault travels with the refusal, for GeneratedParsableAttribute.Reads: the message names it for a
        // reader, and no code should take it from a message.
        throw new FormatException($"{typeof(TValueObject).Name} refused the input ({text}).{Refusals.RefusedValue}") { Data = { [RefusedFault] = new Refused(fault, text) } };
    }

    /// <summary>The key under which <see cref="OrFormatException{TValueObject, TFault}"/> leaves the fault in the exception's data.</summary>
    private static readonly object RefusedFault = new();

    private sealed record Refused(object Fault, string? Text);

    /// <summary>The fault <see cref="OrFormatException{TValueObject, TFault}"/> threw <paramref name="refusal"/> for, and what it prints.</summary>
    internal static (object Fault, string? Text)? RefusedWith(FormatException refusal) =>
        refusal.Data[RefusedFault] is Refused refused ? (refused.Fault, refused.Text) : null;

    /// <summary>
    /// Unwraps a result whose input the call site has declared it owns, and throws if the value
    /// object refused it anyway: the generated <c>FromKnownGood</c>.
    /// </summary>
    /// <remarks>
    /// <paramref name="source"/> carries the caller's argument <i>expression</i> in place of the
    /// value, so an argument that holds a secret cannot reach the message.
    /// </remarks>
    /// <param name="result">What the value object's <c>Create</c> returned.</param>
    /// <param name="source">The caller's argument expression, if the compiler supplied it.</param>
    /// <typeparam name="TValueObject">The value object type.</typeparam>
    /// <typeparam name="TFault">The fault type.</typeparam>
    /// <returns>The value object.</returns>
    /// <exception cref="InvalidOperationException">The value object refused the input.</exception>
    public static TValueObject OrInvalidOperationException<TValueObject, TFault>(Result<TValueObject, TFault> result, string? source)
        where TValueObject : notnull
        where TFault : notnull
    {
        if (result.TryGetValue(out var value, out var fault)) return value;

        throw new InvalidOperationException(
            source is null
                ? $"{typeof(TValueObject).Name} refused a value the call site declared known-good ({FaultText.Of(fault)}).{Refusals.RefusedKnownGood}"
                : $"{typeof(TValueObject).Name} refused {source}, which the call site declared known-good ({FaultText.Of(fault)}).{Refusals.RefusedKnownGood}"
        );
    }

    /// <summary>
    /// The refusal of a null given to <c>From</c> of a value object over a reference type: <c>Value</c>
    /// promises it never holds one, as <c>Option.Some</c> refuses one.
    /// </summary>
    /// <typeparam name="TValueObject">The value object type.</typeparam>
    /// <param name="parameterName">The parameter the null was given to.</param>
    /// <returns>The exception, to throw.</returns>
    public static ArgumentNullException NullRefused<TValueObject>(string parameterName) =>
        new(parameterName, $"{typeof(TValueObject).Name} wraps no null. Where the value can be absent, declare the property or parameter as {typeof(TValueObject).Name}?.{Refusals.NullToValueObject}");
}
