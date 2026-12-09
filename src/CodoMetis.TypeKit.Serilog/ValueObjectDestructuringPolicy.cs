using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Runtime.CompilerServices;
using CodoMetis.TypeKit.CompilerServices;
using Serilog.Core;
using Serilog.Events;

namespace CodoMetis.TypeKit.Serilog;

/// <summary>
/// Destructures a value object or a closed set as what it prints: a scalar of its <c>ToString()</c>,
/// never its properties.
/// </summary>
/// <remarks>
/// <para>
/// Without it, <c>{@Email}</c> and every value object inside a destructured record are logged as
/// <c>{ Value: … }</c>, read from the public <c>Value</c>: a value object that masks itself with a
/// hand-written <c>ToString()</c> is logged unmasked there, and nowhere else (spikes/SensitiveValues,
/// finding 4). With it, Serilog logs a value object as Microsoft.Extensions.Logging does, as its text.
/// A closed set was logged by its properties too, its constant data and its hand-written
/// <c>ToString()</c>'s text bypassed alike; it is its name, or what its own <c>ToString()</c> prints.
/// </para>
/// <para>
/// The text is handed back to the <see cref="ILogEventPropertyValueFactory"/> Serilog passes in, as Serilog's own
/// <c>Destructure.ByTransforming</c> does, never wrapped in a <see cref="ScalarValue"/> here: Serilog then applies its
/// limits to it as to any string it destructures. A long value object is cut to
/// <c>Destructure.ToMaximumStringLength</c>, and one at <c>Destructure.ToMaximumDepth</c> is captured as null
/// (decision 156, KB-096). Wrapped here, its text reached every sink whole, past the limit the application set (#399).
/// </para>
/// <para>
/// Recognised by the <see cref="GeneratedValueObjectAttribute"/> every value object carries and the
/// <see cref="GeneratedClosedSetAttribute"/> every closed set carries, never by a name or by
/// <see cref="Type.GetInterfaces"/>, and remembered per type.
/// </para>
/// <para>
/// Remembered weakly. The policy is asked about every type Serilog destructures, value object or not, and a
/// static dictionary of them held each one for the life of the process: a type of a collectible
/// <see cref="System.Runtime.Loader.AssemblyLoadContext"/>, a plugin's or a scripting host's, kept its
/// context from unloading after the logger was gone (#364). A <see cref="ConditionalWeakTable{TKey, TValue}"/>
/// keeps an answer for as long as its type lives and no longer, and the answers hold no type.
/// </para>
/// </remarks>
internal sealed class ValueObjectDestructuringPolicy : IDestructuringPolicy
{
    private static readonly ConditionalWeakTable<Type, object> PrintedTypes = new();

    /// <summary>The two answers, shared by every type: neither refers to the type it answers for.</summary>
    private static readonly object Printed = new(), Destructured = new();

    public bool TryDestructure(object value, ILogEventPropertyValueFactory propertyValueFactory, [NotNullWhen(true)] out LogEventPropertyValue? result)
    {
        if (!PrintsItself(value.GetType()))
        {
            result = null;
            return false;
        }

        // Handed back to Serilog, as its own Destructure.ByTransforming hands back what it projects: the text is then
        // a string Serilog captures, cut to Destructure.ToMaximumStringLength and stopped at ToMaximumDepth (#399).
        result = propertyValueFactory.CreatePropertyValue(value.ToString(), destructureObjects: true);
        return true;
    }

    /// <summary>A boxed nullable arrives as its underlying type, so the type itself is the value object.</summary>
    private static bool PrintsItself(Type type) =>
        ReferenceEquals(Printed, PrintedTypes.GetValue(type, static candidate =>
            (candidate.GetCustomAttribute<GeneratedValueObjectAttribute>(inherit: false) is { } valueObject && valueObject.ValueObjectType == candidate)
         || (candidate.GetCustomAttribute<GeneratedClosedSetAttribute>(inherit: false) is { } set && set.SetType == candidate)
                ? Printed
                : Destructured));
}
