using System.Collections.Immutable;
using CodoMetis.TypeKit.Analyzers;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace CodoMetis.TypeKit.Unions.Tests;

/// <summary>
/// CMTK0010 over C# 15's unions and closed classes, under a compiler that compiles them: Microsoft.CodeAnalysis 5.9.0,
/// whose <c>ITypeSymbol.IsUnion</c> and <c>IsClosed</c> the analyzer asks (decision 142, KB-080).
/// </summary>
/// <remarks>
/// <para>
/// The analyzers' own tests run Microsoft.CodeAnalysis 5.0.0, which compiles C# 14 and has neither property, so there
/// the analyzer reads <c>[Union]</c> and <c>[IsClosedType]</c> (<c>TypeArgumentKinds.Candidates11</c>). Here a union is
/// declared <c>union Pet(Cat, Dog)</c>, which shows no <c>[Union]</c> in source, and a closed class <c>closed class
/// Shape</c>, which shows no <c>[IsClosedType]</c> anywhere: read by attribute, both were refused.
/// </para>
/// <para>
/// Each row is a field whose type closes one generic over one argument, with the breach CMTK0010 reports or none: the
/// two new attributes, and what the others answer for the new kinds (decision 143).
/// </para>
/// </remarks>
public sealed class UnionConstraintTests
{
    private const string Library =
        """
        namespace Elsewhere;

        public sealed record Bird;
        public union Flock(Bird, int);
        public closed class Vehicle;
        public sealed class Car : Vehicle;
        """;

    private const string Declarations =
        """
        #nullable enable
        using System.Runtime.CompilerServices;
        using CodoMetis.TypeKit;

        public sealed record Cat;
        public sealed record Dog;
        public union Pet(Cat, Dog);
        public readonly union FrozenPet(Cat, int);
        [Union] public struct Written : IUnion { public Written(Cat value) => Value = value; public object? Value { get; } }
        [Union] public class OpenWritten : IUnion { public OpenWritten(Cat value) => Value = value; public object? Value { get; } }
        public struct NotAUnion : IUnion { public object? Value => null; }
        public closed class Shape;
        public sealed class Circle : Shape;
        public closed record Animal;
        public abstract class Plain;

        public sealed class UnionOnly<[UnionType] T>;
        public sealed class ClosedOnly<[ClosedHierarchy] T>;
        public sealed class AbstractOnly<[Abstract] T>;
        public sealed class SealedOnly<[Sealed] T>;
        public sealed class ConcreteOnly<[Concrete] T>;
        public sealed class RecordOnly<[Record] T>;
        public sealed class UnsealedOnly<[Unsealed] T>;
        public sealed class ReadOnlyOnly<[ReadOnlyStruct] T>;
        public sealed class ValueObjectOnly<[ValueObject] T>;
        """;

    /// <summary>A generic closed over an argument, and the end of the message CMTK0010 reports for it, or none.</summary>
    public static TheoryData<string, string, string?> Rows() => new()
    {
        // [UnionType]: a union, however declared, and nothing else.
        { "UnionOnly", "Pet", null },
        { "UnionOnly", "FrozenPet", null },
        { "UnionOnly", "Written", null },
        { "UnionOnly", "OpenWritten", null },
        { "UnionOnly", "Elsewhere.Flock", null },
        { "UnionOnly", "NotAUnion", "is not a union" },
        { "UnionOnly", "Pet?", "is not a union" },
        { "UnionOnly", "Cat", "is not a union" },
        { "UnionOnly", "Shape", "is not a union" },

        // [ClosedHierarchy]: a closed class or record, and nothing else, a subtype included.
        { "ClosedOnly", "Shape", null },
        { "ClosedOnly", "Animal", null },
        { "ClosedOnly", "Elsewhere.Vehicle", null },
        { "ClosedOnly", "Circle", "is not a closed class or record" },
        { "ClosedOnly", "Elsewhere.Car", "is not a closed class or record" },
        { "ClosedOnly", "Plain", "is not a closed class or record" },
        { "ClosedOnly", "Pet", "is not a closed class or record" },

        // The other attributes: a union is the struct or class it is declared as, a closed class an abstract class.
        { "SealedOnly", "Pet", null },
        { "SealedOnly", "OpenWritten", "is not sealed" },
        { "ConcreteOnly", "Pet", null },
        { "ConcreteOnly", "Shape", "is not a concrete class, record or struct" },
        { "AbstractOnly", "Shape", null },
        { "AbstractOnly", "Pet", "is not an abstract class or record" },
        { "RecordOnly", "Animal", null },
        { "RecordOnly", "Pet", "is not a record" },
        { "ReadOnlyOnly", "FrozenPet", null },
        { "ReadOnlyOnly", "Pet", "is not a readonly struct" },
        { "ValueObjectOnly", "Pet", "is not a value object (IValue<T>)" },
        // Until 3.0.0, though no other assembly can derive from it (decision 143, KB-081).
        { "UnsealedOnly", "Shape", null },
        { "UnsealedOnly", "Elsewhere.Vehicle", null },
    };

    [Theory]
    [MemberData(nameof(Rows))]
    public async Task Each_argument_is_reported_as_the_compiler_says_it_is(string generic, string argument, string? breach)
    {
        var diagnostics = await Analyze($"public static class Use {{ public static {generic}<{argument}>? Field; }}");

        if (breach is null)
        {
            diagnostics.ShouldBeEmpty();
            return;
        }

        diagnostics.ShouldHaveSingleItem().GetMessage().ShouldBe($"'{argument.Replace("Elsewhere.", "")}', the type argument for 'T' of '{generic}<T>', {breach}");
    }

    /// <summary>A closed class is abstract, so <c>[ClosedHierarchy]</c> proves <c>[Abstract]</c>; nothing but the attributes proves the new two.</summary>
    [Fact]
    public async Task A_forwarding_parameter_proves_abstract_by_closed_and_the_new_two_by_themselves_alone()
    {
        var diagnostics = await Analyze(
            """
            public abstract class Forwarded<[CodoMetis.TypeKit.ClosedHierarchy] T> { public AbstractOnly<T>? Proved; }
            public abstract class Leaky<T> { public UnionOnly<T>? Unproved; public ClosedOnly<T>? AlsoUnproved; }
            """);

        diagnostics.Select(diagnostic => diagnostic.GetMessage()).Order().ShouldBe(
        [
            "'T', the type argument for 'T' of 'ClosedOnly<T>', is a type parameter that does not carry [ClosedHierarchy]",
            "'T', the type argument for 'T' of 'UnionOnly<T>', is a type parameter that does not carry [UnionType]",
        ]);
    }

    /// <summary>The compiler the rows run under answers for itself: without it, a union declared with <c>union</c> was refused.</summary>
    [Fact]
    public void The_compiler_has_its_own_answer()
    {
        typeof(ITypeSymbol).GetProperty("IsUnion").ShouldNotBeNull();
        typeof(ITypeSymbol).GetProperty("IsClosed").ShouldNotBeNull();
    }

    private static async Task<ImmutableArray<Diagnostic>> Analyze(string use)
    {
        var cancellation = TestContext.Current.CancellationToken;
        var parse        = new CSharpParseOptions(LanguageVersion.Preview);
        var options      = new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable);

        var library = CSharpCompilation.Create("Elsewhere", [CSharpSyntaxTree.ParseText(Library, parse, cancellationToken: cancellation)], Framework.Value, options);
        using var image = new MemoryStream();
        var emitted = library.Emit(image, cancellationToken: cancellation);
        emitted.Success.ShouldBeTrue(string.Join(Environment.NewLine, emitted.Diagnostics));

        var compilation = CSharpCompilation.Create(
            "Use",
            [CSharpSyntaxTree.ParseText(Declarations, parse, cancellationToken: cancellation), CSharpSyntaxTree.ParseText(use, parse, cancellationToken: cancellation)],
            [.. Framework.Value, MetadataReference.CreateFromImage(image.ToArray()), MetadataReference.CreateFromFile(typeof(Option<>).Assembly.Location)],
            options);

        compilation.GetDiagnostics(cancellation).Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).ShouldBeEmpty();

        return await compilation.WithAnalyzers([new TypeArgumentConstraintAnalyzer()]).GetAnalyzerDiagnosticsAsync(cancellation);
    }

    /// <summary>
    /// The shared framework this test runs on, .NET 11, which declares <c>UnionAttribute</c>, <c>IUnion</c> and
    /// <c>IsClosedTypeAttribute</c>: its managed assemblies, as the runtime lists them. The folder also holds native
    /// libraries, named <c>*.dll</c> on Windows, which the compiler refuses (CS0009).
    /// </summary>
    private static readonly Lazy<MetadataReference[]> Framework = new(() =>
        [.. ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
             .Where(path => string.Equals(Path.GetDirectoryName(path), Path.GetDirectoryName(typeof(object).Assembly.Location), StringComparison.OrdinalIgnoreCase))
             .Select(path => MetadataReference.CreateFromFile(path))]);
}
