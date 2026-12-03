using Metalama.Framework.Aspects;
using Metalama.Framework.Code;

namespace CodoMetis.TypeKit.Generators;

/// <summary>
/// The <c>{TSelf}Extensions</c> class beside a value object: its name, its accessibility, and what
/// may already own that name.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="NameOwner"/> reads the namespace's types, and it runs in the fabric, when the aspects
/// are selected and nothing has been introduced yet.
/// </para>
/// <para>
/// It finds a type by enumerating the namespace and comparing names, never with <c>OfName</c>.
/// Metalama builds a collection's by-name index lazily and without a lock, and the fabric runs this
/// for every value object in parallel on one code model. An <c>OfName</c> that overlapped another
/// caller completing the collection returned nothing for a declared <c>TakenNameExtensions</c>, and
/// the aspect introduced a second one: CS0260, or LAMA0531 where Metalama's own check still saw it.
/// That was one build in 23 in the fabric, and one in 12 in the companion aspect before it.
/// Enumerating goes through the collection's lock and missed none in 600 builds
/// (spikes/ConcurrentNamespaceTypes).
/// </para>
/// </remarks>
[CompileTime]
internal static class CompanionClass
{
    /// <summary><c>OrderIdExtensions</c> for <c>OrderId</c>, and for <c>Order.Id</c>.</summary>
    public static string Name(INamedType type)
    {
        var name = type.Name;

        for (var container = type.DeclaringType; container is not null; container = container.DeclaringType)
            name = container.Name + name;

        return name + "Extensions";
    }

    /// <summary>
    /// Public when the value object and every type it is nested in are public, internal when any of
    /// them is internal or protected internal, and <see langword="null"/> when one is private,
    /// protected or private protected: the class sits at namespace level, so it can neither be more
    /// visible than the value object (CS0051) nor refer to one it cannot reach (CS0122). A
    /// <c>protected internal</c> type is reached from anywhere in its assembly, as an internal one is; a
    /// <c>private protected</c> one only from a derived type, which a static class never is.
    /// </summary>
    public static Accessibility? NamespaceLevelAccessibility(INamedType type)
    {
        var result = Accessibility.Public;

        for (INamedType? current = type; current is not null; current = current.DeclaringType)
        {
            switch (current.Accessibility)
            {
                case Accessibility.Public:
                    break;
                case Accessibility.Internal or Accessibility.ProtectedInternal:
                    result = Accessibility.Internal;
                    break;
                default:
                    return null;
            }
        }

        return result;
    }

    /// <summary>
    /// What already has the companion class's name in the value object's namespace: a declared type,
    /// or another value object whose own companion would get the same name. Both value objects of a
    /// clash get the answer, so both report it. Called from the fabric only, before any introduction.
    /// </summary>
    public static string? NameOwner(INamedType valueObject)
    {
        var className = Name(valueObject);
        var types = valueObject.ContainingNamespace.Types;

        if (types.FirstOrDefault(type => type.Name == className) is { } declared)
            return $"the type '{declared.ToDisplayString()}'";

        var rival = AllTypes(types)
            .FirstOrDefault(type => !type.Equals(valueObject)
                                 && ValueObjectTypes.IsValueObject(type)
                                 && NamespaceLevelAccessibility(type) is not null
                                 && Name(type) == className);

        return rival is null ? null : $"the extension class of '{rival.ToDisplayString()}'";
    }

    private static IEnumerable<INamedType> AllTypes(IEnumerable<INamedType> types) =>
        types.SelectMany(type => AllTypes(type.Types).Prepend(type));
}
