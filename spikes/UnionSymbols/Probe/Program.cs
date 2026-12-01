using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

// The net11.0 reference assemblies, where UnionAttribute, IUnion and IsClosedTypeAttribute live.
var packs = Path.Combine(Path.GetDirectoryName(typeof(object).Assembly.Location)!, "..", "..", "..", "packs", "Microsoft.NETCore.App.Ref", "11.0.0", "ref", "net11.0");
var references = Directory.GetFiles(packs, "*.dll").Select(path => (MetadataReference)MetadataReference.CreateFromFile(path)).ToList();

const string Library = """
    using System.Runtime.CompilerServices;
    namespace Lib;
    public sealed record Cat;
    public sealed record Dog;
    public union Pet(Cat, Dog);
    public union NumberOrText(int, string);
    [Union] public struct CustomStruct : IUnion
    {
        public CustomStruct(Cat value) => Value = value;
        public CustomStruct(Dog value) => Value = value;
        public object? Value { get; }
    }
    [Union] public sealed class CustomClass : IUnion
    {
        public CustomClass(Cat value) => Value = value;
        public object? Value { get; }
    }
    public struct OnlyInterface : IUnion { public object? Value => null; }
    public closed class Shape;
    public sealed class Circle : Shape;
    public closed record Animal;
    public sealed record Bird : Animal;
    public abstract class PlainAbstract;
    public readonly record struct ReadOnlyRecordStruct(int X);
    """;

var parse = CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.Preview);
var options = new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable);
var library = CSharpCompilation.Create("Lib", [CSharpSyntaxTree.ParseText(Library, parse)], references, options);

Console.WriteLine($"Roslyn {typeof(CSharpCompilation).Assembly.GetName().Version}, language {parse.LanguageVersion} ({parse.SpecifiedLanguageVersion})");
foreach (var name in new[] { "IsUnion", "IsClosed", "UnionCaseTypes" })
{
    var property = typeof(ITypeSymbol).GetProperty(name);
    var marks = property is null ? "absent" : string.Join(", ", property.GetCustomAttributesData().Concat(property.GetMethod!.GetCustomAttributesData())
        .Where(a => a.AttributeType.Name == "ExperimentalAttribute").Select(a => $"[Experimental({a.ConstructorArguments[0].Value})]"));
    Console.WriteLine($"ITypeSymbol.{name}: {(marks.Length == 0 ? "public, not experimental" : marks)}");
}
Report("library diagnostics", library.GetDiagnostics().Where(d => d.Severity >= DiagnosticSeverity.Warning).Select(d => d.ToString()));

using var image = new MemoryStream();
var emitted = library.Emit(image);
Console.WriteLine($"emit: {emitted.Success}");
image.Position = 0;
// With an argument, the library is read from that file: one a newer compiler emitted, read by this one.
if (emitted.Success) File.WriteAllBytes(Path.Combine(AppContext.BaseDirectory, "Lib.dll"), image.ToArray());
var metadata = args.Length > 0
    ? MetadataReference.CreateFromFile(args[0])
    : MetadataReference.CreateFromImage(ImmutableArray.Create(image.ToArray()));

const string Consumer = """
    namespace Use;
    public sealed class Square : Lib.Shape;
    public sealed record Fish : Lib.Animal;
    """;
var consumer = CSharpCompilation.Create("Use", [CSharpSyntaxTree.ParseText(Consumer, parse)], [.. references, metadata], options);
Report("consumer deriving from a closed class of another assembly", consumer.GetDiagnostics().Where(d => d.Severity >= DiagnosticSeverity.Warning).Select(d => d.ToString()));

// Shapes at the edges: an unsealed custom union, a readonly union, a nullable union, the closed attribute written by hand.
const string Edges = """
    using System.Runtime.CompilerServices;
    namespace Edge;
    public sealed record Cat;
    [Union] public class OpenUnion : IUnion { public OpenUnion(Cat value) => Value = value; public object? Value { get; } }
    public readonly union ReadOnlyPet(Cat, int);
    public union Pet(Cat, int);
    [IsClosedType] public abstract class HandClosed;
    public static class Uses { public static Pet? Maybe; }
    """;
var edges = CSharpCompilation.Create("Edge", [CSharpSyntaxTree.ParseText(Edges, parse)], references, options);
Report("edge diagnostics", edges.GetDiagnostics().Where(d => d.Severity >= DiagnosticSeverity.Warning).Select(d => d.ToString()));
foreach (var name in new[] { "OpenUnion", "ReadOnlyPet", "Pet", "HandClosed" })
{
    var type = edges.GetTypeByMetadataName($"Edge.{name}");
    if (type is null) { Console.WriteLine($"{name}: not declared"); continue; }
    Console.WriteLine($"{name}: kind {type.TypeKind}, sealed {type.IsSealed}, abstract {type.IsAbstract}, readonly {type.IsReadOnly}, IsUnion {Reflected(type, "IsUnion")}, IsClosed {Reflected(type, "IsClosed")}, attributes [{string.Join(", ", type.GetAttributes().Select(a => a.AttributeClass?.Name))}]");
}
var maybe = ((IFieldSymbol)edges.GetTypeByMetadataName("Edge.Uses")!.GetMembers("Maybe")[0]).Type;
Console.WriteLine($"Pet?: {maybe.ToDisplayString()}, IsUnion {Reflected(maybe, "IsUnion")}");
Console.WriteLine();

string[] names = ["Pet", "NumberOrText", "CustomStruct", "CustomClass", "OnlyInterface", "Shape", "Circle", "Animal", "PlainAbstract", "ReadOnlyRecordStruct"];
var union  = library.GetTypesByMetadataName("System.Runtime.CompilerServices.UnionAttribute");
var iunion = library.GetTypesByMetadataName("System.Runtime.CompilerServices.IUnion");
var closed = library.GetTypesByMetadataName("System.Runtime.CompilerServices.IsClosedTypeAttribute");
Console.WriteLine($"resolved: UnionAttribute {union.Length}, IUnion {iunion.Length}, IsClosedTypeAttribute {closed.Length}");

foreach (var (label, compilation) in new[] { ("source", (Compilation)library), ("metadata", consumer) })
{
    Console.WriteLine();
    Console.WriteLine($"## {label}");
    foreach (var name in names)
    {
        var type = compilation.GetTypeByMetadataName($"Lib.{name}");
        if (type is null) { Console.WriteLine($"{name}: not declared"); continue; }
        Console.WriteLine($"{name}: kind {type.TypeKind}, value {type.IsValueType}, sealed {type.IsSealed}, abstract {type.IsAbstract}, record {type.IsRecord}, readonly {type.IsReadOnly}"
#if ROSLYN_5_12
            + $", IsUnion {type.IsUnion}, IsClosed {type.IsClosed}, cases [{string.Join(", ", type.UnionCaseTypes.Select(c => c.Name))}]"
#endif
        );
        Console.WriteLine($"    reflected from ITypeSymbol: IsUnion {Reflected(type, "IsUnion")}, IsClosed {Reflected(type, "IsClosed")}");
        Console.WriteLine($"    attributes [{string.Join(", ", type.GetAttributes().Select(a => a.AttributeClass?.ToDisplayString()))}]");
        Console.WriteLine($"    interfaces [{string.Join(", ", type.AllInterfaces.Select(i => i.ToDisplayString()))}]");
        Console.WriteLine($"    public constructors [{string.Join("; ", type.InstanceConstructors.Where(c => c.DeclaredAccessibility == Accessibility.Public).Select(c => c.ToDisplayString()))}]");
        Console.WriteLine($"    fields [{string.Join(", ", type.GetMembers().OfType<IFieldSymbol>().Select(f => f.Name))}], Value: {type.GetMembers("Value").FirstOrDefault()?.ToDisplayString()}");
    }
}

static string Reflected(ITypeSymbol type, string name) =>
    typeof(ITypeSymbol).GetProperty(name) is { PropertyType: var t } property && t == typeof(bool) ? property.GetValue(type)!.ToString()! : "absent";

static void Report(string title, IEnumerable<string> lines)
{
    Console.WriteLine($"{title}:");
    foreach (var line in lines) Console.WriteLine($"    {line}");
}
