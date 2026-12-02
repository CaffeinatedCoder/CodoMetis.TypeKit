using CodoMetis.TypeKit.ClosedSets;

namespace CodoMetis.TypeKit.AspNetCore;

/// <summary>
/// What the satellite knows of a fault type, an enum or a closed set: its members, and each member's
/// name, qualified name, kind and description. The mapping, the startup check, the document and the
/// response read a fault type through this alone, so an enum and a closed set take the same path.
/// </summary>
/// <remarks>
/// Made once per type, by the registration overload whose constraint says which it is, so nothing
/// reflects: an enum's members come from <see cref="Enum.GetValues{TEnum}"/>, a set's from its
/// <c>All</c>, and an enum's names from <see cref="Enum.GetNames{TEnum}"/>, which lists them in the order
/// of the values. A member's kind and description are read through <see cref="IFault"/>, which a fault
/// set's members implement and an enum's never do.
/// </remarks>
internal sealed class FaultType<TFault> where TFault : notnull
{
    private readonly Func<TFault, string> _name;
    private readonly Func<TFault, string> _qualifiedName;
    private readonly IReadOnlyDictionary<string, TFault>? _declared;

    internal FaultType(string typeName, IReadOnlyList<TFault> members, Func<TFault, string> name, Func<TFault, string> qualifiedName, IReadOnlyDictionary<string, TFault>? declared = null)
    {
        TypeName = typeName;
        Members = members;
        _name = name;
        _qualifiedName = qualifiedName;
        _declared = declared;
    }

    /// <summary>The fault type's name, as every message names it.</summary>
    public string TypeName { get; }

    /// <summary>Every member once, in declaration order: an enum's alias, <c>Gone = Missing</c>, is the member whose value it has.</summary>
    public IReadOnlyList<TFault> Members { get; }

    public string NameOf(TFault fault) => _name(fault);

    public string QualifiedNameOf(TFault fault) => _qualifiedName(fault);

    /// <summary>The member's kind, where it is a fault set's member; an enum's has none.</summary>
    public static FaultKind? KindOf(TFault fault) => fault is IFault member ? member.Kind : null;

    /// <summary>The member's description, where it is a fault set's member that declares one.</summary>
    public static string? DescriptionOf(TFault fault) => fault is IFault member ? member.Description : null;

    /// <summary>
    /// The member of that name, compared ordinally. An enum is asked for every name it declares, so an alias
    /// finds the member whose value it has: read back through <see cref="NameOf"/>, <c>Gone = Missing</c>
    /// prints <c>Missing</c>, and <c>nameof(LookupFault.Gone)</c> named no member (#367).
    /// </summary>
    public bool TryFind(string name, out TFault fault)
    {
        if (_declared is not null) return _declared.TryGetValue(name, out fault!);

        foreach (var member in Members)
        {
            if (string.Equals(NameOf(member), name, StringComparison.Ordinal))
            {
                fault = member;
                return true;
            }
        }

        fault = default!;
        return false;
    }
}

/// <summary>Makes the <see cref="FaultType{TFault}"/> of an enum or a closed set, each under the constraint that says which.</summary>
internal static class FaultTypes
{
    /// <summary>
    /// An enum's members, each qualified after the enum's nesting chain, <c>Billing.Fault.NotFound</c>,
    /// as a closed set's generated <c>QualifiedName</c> is, so two nested enums of one simple name stay apart.
    /// </summary>
    public static FaultType<TEnum> Enum<TEnum>() where TEnum : struct, Enum
    {
        var typeName = NameOf(typeof(TEnum));
        var values   = System.Enum.GetValues<TEnum>();
        var names    = System.Enum.GetNames<TEnum>();
        var declared = new Dictionary<string, TEnum>(StringComparer.Ordinal);

        // A value is listed once for each name that has it, and the names beside the values, in one order.
        for (var index = 0; index < names.Length; index++) declared[names[index]] = values[index];

        return new(typeName, [.. values.Distinct()], static fault => fault.ToString(), fault => $"{typeName}.{fault}", declared);
    }

    public static FaultType<TSet> Set<TSet>() where TSet : class, IClosedSet<TSet> =>
        new(NameOf(typeof(TSet)), TSet.All, static fault => fault.Name, static fault => fault.QualifiedName);

    /// <summary>A fault type's name as every message names it, and as C# writes it: <c>Billing.Fault</c> for a nested one.</summary>
    public static string NameOf(Type faultType) => TypeNames.NestingChain(faultType, ".");
}
