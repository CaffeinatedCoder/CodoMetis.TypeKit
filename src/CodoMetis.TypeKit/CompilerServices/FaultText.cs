#if NET11_0_OR_GREATER
using System.Runtime.CompilerServices;
#endif

namespace CodoMetis.TypeKit.CompilerServices;

/// <summary>How a refusal prints the fault it names.</summary>
internal static class FaultText
{
    /// <summary>
    /// What <paramref name="fault"/> prints, and for a C# 15 union what the case it holds prints.
    /// </summary>
    /// <remarks>
    /// A union declares no <c>ToString()</c> unless its author writes one, so it prints its type's name, as
    /// <see cref="ValueType.ToString()"/> does: the message named the union and never which case refused the
    /// value, where an enum fault prints its member and a record fault itself (#331). A union that prints
    /// anything else has a <c>ToString()</c> of its own, and keeps it. The case is read through
    /// <c>IUnion.Value</c>, which the union's own type implements, so nothing is looked up that trimming
    /// could remove. A case that is a union is read the same way, to a depth no declaration reaches.
    /// </remarks>
    public static string? Of<TFault>(TFault fault) where TFault : notnull
    {
#if NET11_0_OR_GREATER
        object printed = fault;

        for (var depth = 0; depth < 8 && printed is IUnion { Value: { } held } && PrintsItsTypeName(printed); depth++)
            printed = held;

        return printed.ToString();
#else
        return fault.ToString();
#endif
    }

#if NET11_0_OR_GREATER
    private static bool PrintsItsTypeName(object union) => string.Equals(union.ToString(), union.GetType().ToString(), StringComparison.Ordinal);
#endif
}
