using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Runtime.CompilerServices;
using System.Runtime.Versioning;
using System.Text.RegularExpressions;
using CodoMetis.TypeKit.AspNetCore;
using CodoMetis.TypeKit.EntityFrameworkCore;
using CodoMetis.TypeKit.Testing;

namespace CodoMetis.TypeKit.Oracles.Tests;

/// <summary>
/// The public surface of the shipping libraries on every target they have: one key per public member declared on a
/// public type, <c>TypeName.Member</c>, nested types joined with <c>+</c> and generic arity dropped
/// (<c>Result.CatchAsync</c>, <c>FaultResponse.WithoutFaultName</c>).
/// </summary>
/// <remarks>
/// <para>
/// Every key must be named by a claim's <c>surfaces</c> or by a waiver in <c>test/oracles/surface-waivers.json</c>,
/// so a public member cannot be added without deciding which oracle holds it, or saying why none should.
/// </para>
/// <para>
/// A library with two targets is two assemblies, and one may have a member the other lacks:
/// <c>UnionAssertions.ShouldBeCase</c> is in the Testing package's <c>net11.0</c> asset only (design/adr/0141). This
/// process loads one asset of each library, so the surface is not what it loads. The build hands over every
/// assembly every library builds, one per target (<c>SurfaceAssemblies</c>, written by the project file), and each
/// is read as metadata, which needs no runtime of its target. The surface is their union: a member of any target is
/// claimed or waived, and a claim may name a member that only one target has (issue 330).
/// </para>
/// <para>
/// Overloads collapse into one key. The compiler's grouping types of C# 14 <c>extension</c> blocks are skipped, their
/// members are listed on the static class, as are explicit interface implementations and accessors. The generators
/// and the analyzers are left out: their public surface is what they generate and the diagnostics they report.
/// </para>
/// </remarks>
internal static class ApiSurface
{
    /// <summary>
    /// One type per shipping library, so a satellite that is split off is still found. Their assemblies are the ones
    /// this process loads, which reflection reads: the second answer the metadata reader is held to.
    /// </summary>
    private static readonly Type[] AssemblyMarkers =
    [
        typeof(Option<>),
        typeof(FaultResponse),
        typeof(ValueObjectConverter<,>),
        typeof(global::Serilog.TypeKitSerilogExtensions),
        typeof(TypeKitAssertionException),
    ];

    /// <summary>The assemblies this process loads, one per shipping library.</summary>
    internal static IReadOnlyList<Assembly> Loaded { get; } = [.. AssemblyMarkers.Select(marker => marker.Assembly).Distinct()];

    /// <summary>Every assembly a shipping library builds, one per library and target, each with the members it has.</summary>
    internal static IReadOnlyList<Asset> Assets { get; } = ReadAssets();

    /// <summary>Every public member key of any target, sorted ordinally.</summary>
    internal static IReadOnlyList<string> Members { get; } =
        [.. Assets.SelectMany(asset => asset.Members).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];

    /// <summary>Compiles a surface pattern: <c>*</c> matches any run of characters, everything else is literal.</summary>
    internal static Regex Pattern(string glob) =>
        new("^" + string.Join(".*", glob.Split('*').Select(Regex.Escape)) + "$", RegexOptions.CultureInvariant);

    /// <summary>The members a pattern names, on any target.</summary>
    internal static IReadOnlyList<string> Matching(string glob)
    {
        var pattern = Pattern(glob);
        return [.. Members.Where(member => pattern.IsMatch(member))];
    }

    /// <summary>The targets that have a member, in order.</summary>
    internal static IReadOnlyList<string> TargetsOf(string member) =>
        [.. Assets.Where(asset => asset.Members.Contains(member)).Select(asset => asset.Target).Distinct(StringComparer.Ordinal).Order(TargetOrder)];

    /// <summary>
    /// A member as a failure names it: the key, and the targets that have it when a library that has it also has a
    /// target without it (<c>UnionAssertions.ShouldBeCase (net11.0 only)</c>).
    /// </summary>
    internal static string Describe(string member)
    {
        var libraries = Assets.Where(asset => asset.Members.Contains(member)).Select(asset => asset.Library).ToHashSet(StringComparer.Ordinal);
        var possible = Assets.Where(asset => libraries.Contains(asset.Library)).Select(asset => asset.Target).Distinct(StringComparer.Ordinal).Count();
        var targets = TargetsOf(member);

        return targets.Count == possible ? member : $"{member} ({string.Join(" and ", targets)} only)";
    }

    /// <summary>The target an assembly was compiled for, as a project file writes it (<c>net11.0</c>).</summary>
    internal static string TargetOf(Assembly assembly) =>
        TargetName(assembly.GetCustomAttribute<TargetFrameworkAttribute>()?.FrameworkName
                   ?? throw new InvalidOperationException($"'{assembly.Location}' names no target framework."));

    /// <summary>The members of a loaded assembly, as reflection lists them.</summary>
    internal static IReadOnlyList<string> Reflected(Assembly assembly)
    {
        var keys = new SortedSet<string>(StringComparer.Ordinal);

        foreach (var type in assembly.GetExportedTypes())
        {
            if (type.Name.Contains('<') || type.GetCustomAttribute<CompilerGeneratedAttribute>() is not null) continue;

            var typeName = Name(type);
            foreach (var member in type.GetMembers(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly))
            {
                switch (member)
                {
                    case Type:
                        continue; // listed as its own type
                    case MethodInfo { IsSpecialName: true } accessor when !accessor.Name.StartsWith("op_", StringComparison.Ordinal):
                        continue; // property and event accessors; the property is the member
                    case MethodInfo { Name: var name } when name.Contains('.') || name.Contains('<'):
                        continue; // explicit interface implementations and compiler-generated members
                }

                keys.Add($"{typeName}.{(member is ConstructorInfo ? ".ctor" : member.Name)}");
            }
        }

        return [.. keys];
    }

    /// <summary>The members of an assembly file by the rules of <see cref="Reflected"/>, read from its metadata.</summary>
    internal static Asset Read(string path)
    {
        using var file = new PEReader(File.OpenRead(path));
        var metadata = file.GetMetadataReader();
        var keys = new SortedSet<string>(StringComparer.Ordinal);

        foreach (var type in metadata.TypeDefinitions.Select(metadata.GetTypeDefinition))
        {
            if (!Exported(metadata, type)) continue;
            if (metadata.GetString(type.Name).Contains('<') || Attribute(metadata, type.GetCustomAttributes(), typeof(CompilerGeneratedAttribute)) is not null) continue;

            var typeName = Name(metadata, type);
            var isPublic = new Dictionary<MethodDefinitionHandle, bool>();

            foreach (var handle in type.GetMethods())
            {
                var method = metadata.GetMethodDefinition(handle);
                var name = metadata.GetString(method.Name);
                isPublic[handle] = (method.Attributes & MethodAttributes.MemberAccessMask) == MethodAttributes.Public;

                if (!isPublic[handle]) continue;
                if (name is ".ctor" or ".cctor")
                    keys.Add($"{typeName}..ctor");
                else if ((method.Attributes & MethodAttributes.SpecialName) != 0 && !name.StartsWith("op_", StringComparison.Ordinal))
                    continue; // property and event accessors; the property is the member
                else if (!name.Contains('.') && !name.Contains('<'))
                    keys.Add($"{typeName}.{name}"); // a name with either is an explicit interface implementation or the compiler's own
            }

            foreach (var field in type.GetFields().Select(metadata.GetFieldDefinition))
            {
                if ((field.Attributes & FieldAttributes.FieldAccessMask) == FieldAttributes.Public) keys.Add($"{typeName}.{metadata.GetString(field.Name)}");
            }

            // A property or an event is public when one of its accessors is, as reflection has it.
            foreach (var property in type.GetProperties().Select(metadata.GetPropertyDefinition))
            {
                var accessors = property.GetAccessors();
                if (new[] { accessors.Getter, accessors.Setter }.Concat(accessors.Others).Any(accessor => !accessor.IsNil && isPublic[accessor]))
                    keys.Add($"{typeName}.{metadata.GetString(property.Name)}");
            }

            foreach (var @event in type.GetEvents().Select(metadata.GetEventDefinition))
            {
                var accessors = @event.GetAccessors();
                if (new[] { accessors.Adder, accessors.Remover, accessors.Raiser }.Concat(accessors.Others).Any(accessor => !accessor.IsNil && isPublic[accessor]))
                    keys.Add($"{typeName}.{metadata.GetString(@event.Name)}");
            }
        }

        var assembly = metadata.GetAssemblyDefinition();
        var target = Attribute(metadata, assembly.GetCustomAttributes(), typeof(TargetFrameworkAttribute))
                     ?? throw new InvalidOperationException($"'{path}' names no target framework.");

        // The attribute's one argument: the prolog, then the framework's name as a string.
        var value = metadata.GetBlobReader(target.Value);
        value.ReadUInt16();

        return new Asset(metadata.GetString(assembly.Name), TargetName(value.ReadSerializedString()!), path, [.. keys]);
    }

    private static IReadOnlyList<Asset> ReadAssets()
    {
        const string key = "SurfaceAssemblies";
        var paths = typeof(ApiSurface).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().SingleOrDefault(attribute => attribute.Key == key)?.Value
                    ?? throw new InvalidOperationException(
                        $"The build wrote no '{key}' into this assembly, so no library's surface can be read (NameTheSurfaceAssemblies, in the project file).");

        return
        [
            .. paths.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                    .Distinct(StringComparer.Ordinal)
                    .Select(Read)
                    .OrderBy(asset => asset.Library, StringComparer.Ordinal)
                    .ThenBy(asset => asset.Target, TargetOrder),
        ];
    }

    /// <summary><c>.NETCoreApp,Version=v11.0</c> as <c>net11.0</c>.</summary>
    private static string TargetName(string frameworkName)
    {
        var version = new FrameworkName(frameworkName).Version;
        return $"net{version.Major}.{version.Minor}";
    }

    private static Comparer<string> TargetOrder { get; } =
        Comparer<string>.Create((left, right) => Version.Parse(left[3..]).CompareTo(Version.Parse(right[3..])));

    /// <summary>Public, and nested in nothing that is not: what <see cref="Assembly.GetExportedTypes"/> returns.</summary>
    private static bool Exported(MetadataReader metadata, TypeDefinition type) =>
        (type.Attributes & TypeAttributes.VisibilityMask) switch
        {
            TypeAttributes.Public       => true,
            TypeAttributes.NestedPublic => Exported(metadata, metadata.GetTypeDefinition(type.GetDeclaringType())),
            _                           => false,
        };

    /// <summary>The attribute of that type among a declaration's, whichever assembly the reference to it names.</summary>
    private static CustomAttribute? Attribute(MetadataReader metadata, CustomAttributeHandleCollection attributes, Type type)
    {
        foreach (var attribute in attributes.Select(metadata.GetCustomAttribute))
        {
            if (attribute.Constructor.Kind != HandleKind.MemberReference) continue; // a constructor this assembly defines: no attribute of the framework's
            if (metadata.GetMemberReference((MemberReferenceHandle)attribute.Constructor).Parent is not { Kind: HandleKind.TypeReference } parent) continue;

            var reference = metadata.GetTypeReference((TypeReferenceHandle)parent);
            if (metadata.GetString(reference.Name) == type.Name && metadata.GetString(reference.Namespace) == type.Namespace) return attribute;
        }

        return null;
    }

    private static string Name(Type type) => type.DeclaringType is { } outer ? Name(outer) + "+" + Bare(type.Name) : Bare(type.Name);

    private static string Name(MetadataReader metadata, TypeDefinition type)
    {
        var bare = Bare(metadata.GetString(type.Name));
        return type.GetDeclaringType() is { IsNil: false } outer ? Name(metadata, metadata.GetTypeDefinition(outer)) + "+" + bare : bare;
    }

    /// <summary>A type's name without its generic arity.</summary>
    private static string Bare(string name) => name.IndexOf('`', StringComparison.Ordinal) is var tick and >= 0 ? name[..tick] : name;

    /// <summary>One assembly of a shipping library: the library, the target it was built for, and its public member keys, sorted.</summary>
    internal sealed record Asset(string Library, string Target, string Path, IReadOnlyList<string> Members);
}
