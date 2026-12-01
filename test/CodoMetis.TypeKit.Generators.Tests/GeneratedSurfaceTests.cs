using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using CodoMetis.TypeKit.CompilerServices;
using CodoMetis.TypeKit.Generators.Probes;
using CodoMetis.TypeKit.ValueObjects;

namespace CodoMetis.TypeKit.Generators.Tests;

/// <summary>
/// The public surface the generators give each probe, and each value object these tests declare for
/// themselves, compared with <c>GeneratedSurface.verified.txt</c>.
/// </summary>
/// <remarks>
/// <para>
/// The behaviour tests check what they know to look for. This catches the rest: an aspect change
/// that adds, drops or renames a member, an interface or an attribute shows up as a diff in review
/// instead of shipping unnoticed. The tests' own value objects are in it because the shapes a fix was
/// found for live there: 2.1.0's prerelease stopped generating <c>Parse</c> for a wrapped <c>Parse</c>
/// whose result converts implicitly (<c>OverParsedShape</c>), which ApiCompat, seeing only the packages'
/// own surface, let through.
/// </para>
/// <para>
/// On a mismatch the actual surface is written next to the snapshot as
/// <c>GeneratedSurface.received.txt</c>. If the change is intended, replace the verified file with it.
/// </para>
/// </remarks>
public sealed class GeneratedSurfaceTests
{
    /// <summary>
    /// The namespace of the value objects only the <c>net11.0</c> build declares, over a C# 15 union or a closed class
    /// (<c>UnionWrappingTests</c>) and over a number type .NET 11 adds (<c>Net11NumberTypeTests</c>). They have a snapshot of their own, so the one above is the same on both targets.
    /// </summary>
    private const string Net11Namespace = "CodoMetis.TypeKit.Generators.Tests.Net11";

    [Fact]
    public void The_generated_surface_matches_the_snapshot() =>
        Compare("GeneratedSurface", Render(typeof(ProbeId).Assembly, 19, _ => true) + Render(typeof(GeneratedSurfaceTests).Assembly, 71, type => type.Namespace != Net11Namespace));

#if NET11_0_OR_GREATER
    [Fact]
    public void The_net11_generated_surface_matches_its_snapshot() =>
        Compare("GeneratedSurface.Net11", Render(typeof(GeneratedSurfaceTests).Assembly, 11, type => type.Namespace == Net11Namespace));
#endif

    private static void Compare(string name, string actual)
    {
        var directory = Path.Combine(RepositoryRoot(), "test", "CodoMetis.TypeKit.Generators.Tests");
        var verified  = $"{name}.verified.txt";
        var received  = $"{name}.received.txt";
        var expected  = File.Exists(Path.Combine(directory, verified)) ? File.ReadAllText(Path.Combine(directory, verified)) : "";

        if (actual == expected.ReplaceLineEndings("\n"))
        {
            File.Delete(Path.Combine(directory, received));
            return;
        }

        File.WriteAllText(Path.Combine(directory, received), actual);
        actual.ShouldBe(expected, $"The generated surface changed. Review {received} and, if the change is intended, replace {verified} with it.");
    }

    private static string Render(Assembly assembly, int floor, Func<Type, bool> include)
    {
        var valueObjects = assembly.GetTypes()
                                   .Where(include)
                                   .Where(type => type.GetInterfaces().Any(i => i.IsGenericType && (i.GetGenericTypeDefinition() == typeof(IValueObject<,>) || i.GetGenericTypeDefinition() == typeof(CodoMetis.TypeKit.ClosedSets.IClosedSet<>))))
                                   .OrderBy(type => type.FullName, StringComparer.Ordinal)
                                   .ToList();

        valueObjects.Count.ShouldBeGreaterThanOrEqualTo(floor, assembly.GetName().Name);

        var text = new StringBuilder().Append("# ").Append(assembly.GetName().Name).Append('\n');

        foreach (var type in valueObjects)
        {
            text.Append(Display(type)).Append(type.IsPublic || type.IsNestedPublic ? "" : " (internal)").Append('\n');

            foreach (var line in Lines(type).Order(StringComparer.Ordinal))
                text.Append("  ").Append(line).Append('\n');

            foreach (var line in Companions(assembly, type).Order(StringComparer.Ordinal))
                text.Append("  extension ").Append(line).Append('\n');
        }

        return text.ToString();
    }

    private static IEnumerable<string> Lines(Type type) =>
    [
        .. type.GetInterfaces().Select(i => $"implements {Display(i)}"),
        .. type.GetCustomAttributesData().Where(IsDeclared).Select(attribute => $"attribute {Display(attribute.AttributeType)}"),
        .. type.GetNestedTypes().Select(nested => $"nested {nested.Name} : {string.Join(", ", [Display(nested.BaseType!), .. nested.GetInterfaces().Where(i => !i.IsAssignableFrom(nested.BaseType)).Select(Display)])}{Generated(nested)}"),
        .. Members(type)
    ];

    /// <summary>
    /// The generated extension methods on <paramref name="valueObject"/>, found by what they extend
    /// rather than by their class's name, which is rendered: looked up by name, a renamed class
    /// rendered no companions at all instead of a diff, and an internal one was never listed.
    /// </summary>
    private static IEnumerable<string> Companions(Assembly assembly, Type valueObject) =>
        assembly.GetTypes()
                .Where(type => type.IsDefined(typeof(ExtensionAttribute), false))
                .SelectMany(type => type.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.DeclaredOnly))
                .Where(method => method.IsDefined(typeof(ExtensionAttribute), false)
                              && method.GetParameters()[0].ParameterType is var extended
                              && (extended == valueObject || Nullable.GetUnderlyingType(extended) == valueObject))
                .Select(method => $"{(method.IsPublic ? "" : "internal ")}static {method.DeclaringType!.Name}.{method.Name}({Parameters(method)}) : {Display(method.ReturnType)}{Generated(method)}");

    private static IEnumerable<string> Members(Type type)
    {
        const BindingFlags flags = BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

        foreach (var constructor in type.GetConstructors(flags))
            yield return $"new({Parameters(constructor)}){Generated(constructor)}";

        foreach (var property in type.GetProperties(flags))
            yield return $"{Static(property.GetMethod!)}{property.Name} : {Display(property.PropertyType)}{Generated(property)}";

        foreach (var method in type.GetMethods(flags).Where(method => !method.IsSpecialName || method.Name.StartsWith("op_", StringComparison.Ordinal)))
            yield return $"{Static(method)}{method.Name}{TypeParameters(method)}({Parameters(method)}) : {Display(method.ReturnType)}{Generated(method)}";
    }

    /// <summary>
    /// The contract member a generated member names in its <see cref="GeneratedMemberAttribute"/>, so that a
    /// member the generators introduce without it, or name by another contract, shows up as a diff (decision 128).
    /// </summary>
    private static string Generated(MemberInfo member) =>
        member.GetCustomAttribute<GeneratedMemberAttribute>() is { } generated ? $" [{Display(generated.Contract)}.{generated.Member}]" : "";

    /// <summary>
    /// Leaves out the compiler's own bookkeeping (<c>[Nullable]</c>, <c>[IsReadOnly]</c>), which varies
    /// between compiler versions, but keeps <c>[CompilerGenerated]</c>, which the aspects put there.
    /// </summary>
    private static bool IsDeclared(CustomAttributeData attribute) =>
        attribute.AttributeType.Namespace != "System.Runtime.CompilerServices" || attribute.AttributeType == typeof(System.Runtime.CompilerServices.CompilerGeneratedAttribute);

    private static string Static(MethodBase method) => method.IsStatic ? "static " : "";

    /// <summary>
    /// A generic method's type parameters, and each parameter's ref kind: a hand-written overload that differs from a
    /// generated member only by these sits beside it (#226), and the two read as one line without them.
    /// </summary>
    private static string TypeParameters(MethodInfo method) =>
        method.IsGenericMethodDefinition ? $"<{string.Join(", ", method.GetGenericArguments().Select(Display))}>" : "";

    private static string Parameters(MethodBase method) =>
        string.Join(", ", method.GetParameters().Select(parameter => RefKind(parameter) + Display(parameter.ParameterType)));

    private static string RefKind(ParameterInfo parameter) =>
        !parameter.ParameterType.IsByRef ? "" : parameter.IsOut ? "out " : parameter.IsIn ? "in " : "ref ";

    private static string Display(Type type)
    {
        if (type.IsByRef) return Display(type.GetElementType()!);
        if (Nullable.GetUnderlyingType(type) is { } underlying) return $"{Display(underlying)}?";
        if (!type.IsGenericType) return type.IsNested && !type.IsGenericParameter ? $"{Display(type.DeclaringType!)}.{type.Name}" : type.Name;

        var name = type.Name[..type.Name.IndexOf('`')];
        return $"{name}<{string.Join(", ", type.GetGenericArguments().Select(Display))}>";
    }

    private static string RepositoryRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "CodoMetis.TypeKit.slnx"))) return directory.FullName;
        }

        throw new InvalidOperationException($"No CodoMetis.TypeKit.slnx above {AppContext.BaseDirectory}.");
    }
}
