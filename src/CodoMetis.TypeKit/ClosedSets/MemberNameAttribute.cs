namespace CodoMetis.TypeKit.ClosedSets;

/// <summary>
/// Declares the name of a closed set's member apart from the field that declares it:
/// <c>[MemberName("in-progress")] public static readonly OrderStatus InProgress = new();</c>
/// </summary>
/// <remarks>
/// <para>
/// The name is the member's <see cref="IClosedSet{TSelf}.Name"/>, and so what <c>Parse</c> and
/// <c>TryParse</c> read, what its JSON, its EF Core column and its OpenAPI enum carry, what
/// <c>ToString()</c> prints, and the member's part of <see cref="IClosedSet{TSelf}.QualifiedName"/>.
/// The field can then be renamed without changing stored data or what a client sends. The field's own
/// name is no longer read: one member has one name. <c>Match</c>'s parameters stay named after the
/// fields, since they are C# and not data.
/// </para>
/// <para>
/// CodoMetis.TypeKit.Generators reads the name where the set is compiled, as the constant the compiler
/// made of the argument, so nothing looks for it at run time. A name that is null, empty, or starts or
/// ends with white space, two members of one name, and two whose names differ only in case fail the
/// build (CMTK1024), as does the attribute on a field of a closed set that is none of its members. On a
/// field of any other type it does nothing, which the analyzer reports (CMTK0015).
/// </para>
/// </remarks>
/// <param name="name">The member's name, as it is stored and sent.</param>
[AttributeUsage(AttributeTargets.Field, Inherited = false)]
public sealed class MemberNameAttribute(string name) : Attribute
{
    /// <summary>The member's name, as it is stored and sent.</summary>
    public string Name { get; } = name;
}
