// C# 15's unions and closed classes are the net11.0 run's (RoslynFacts.cs).
#if NET11_0_OR_GREATER
using Microsoft.CodeAnalysis;

namespace CodoMetis.TypeKit.Facts;

/// <summary>
/// design/knowledge/KB-080: the compiler says a type is a C# 15 union or a closed class through
/// <c>ITypeSymbol.IsUnion</c> and <c>IsClosed</c>, public in Microsoft.CodeAnalysis 5.9.0 under
/// <c>[Experimental("RSEXPERIMENTAL006")]</c> and stable in 5.12.0, the SDK 11.0.100's (spikes/UnionSymbols).
/// <c>GetAttributes()</c> shows no <c>[Union]</c> on a union declared with <c>union</c> in source, only once it is
/// emitted, and no <c>[IsClosedType]</c> on a closed class in source or from metadata.
/// </summary>
public sealed class KB080
{
    private const string Library =
        """
        using System.Runtime.CompilerServices;
        namespace Lib;
        public sealed record Cat;
        public union Pet(Cat, int);
        [Union] public struct Written : IUnion { public Written(Cat value) => Value = value; public object? Value { get; } }
        public struct OnlyInterface : IUnion { public object? Value => null; }
        public closed class Shape;
        public sealed class Circle : Shape;
        public abstract class Plain;
        """;

    /// <summary>A type of <see cref="Library"/>, from source and read back from its emitted image.</summary>
    private static (INamedTypeSymbol Source, INamedTypeSymbol Metadata) Both(string name)
    {
        var library  = Roslyn.Compile("Lib", Library);
        var consumer = Roslyn.Compile("Use", "", Roslyn.Emit(library));

        return (library.GetTypeByMetadataName($"Lib.{name}")!, consumer.GetTypeByMetadataName($"Lib.{name}")!);
    }

    private static string[] Attributes(ITypeSymbol type) =>
        [.. type.GetAttributes().Select(attribute => attribute.AttributeClass!.Name).Where(name => name is "UnionAttribute" or "IsClosedTypeAttribute")];

    [Theory]
    [InlineData("Pet", true, false)]
    [InlineData("Written", true, false)]
    [InlineData("OnlyInterface", false, false)]
    [InlineData("Shape", false, true)]
    [InlineData("Circle", false, false)]
    [InlineData("Plain", false, false)]
    public void The_compiler_answers_for_the_type_in_source_and_from_metadata(string name, bool union, bool closed)
    {
        var (source, metadata) = Both(name);

        // Experimental in 5.9.0, the version this target pins; 5.12.0 has them without the attribute.
#pragma warning disable RSEXPERIMENTAL006
        source.IsUnion.ShouldBe(union);
        metadata.IsUnion.ShouldBe(union);
        source.IsClosed.ShouldBe(closed);
        metadata.IsClosed.ShouldBe(closed);
#pragma warning restore RSEXPERIMENTAL006
    }

    [Fact]
    public void A_union_declared_with_union_shows_its_attribute_only_once_emitted()
    {
        var (source, metadata) = Both("Pet");

        Attributes(source).ShouldBeEmpty();
        Attributes(metadata).ShouldBe(["UnionAttribute"]);
        source.AllInterfaces.Select(type => type.Name).ShouldBe(["IUnion"]);
    }

    [Fact]
    public void A_union_in_the_attribute_form_shows_its_attribute_in_source_and_from_metadata()
    {
        var (source, metadata) = Both("Written");

        Attributes(source).ShouldBe(["UnionAttribute"]);
        Attributes(metadata).ShouldBe(["UnionAttribute"]);
    }

    [Fact]
    public void A_closed_class_shows_no_attribute_in_source_or_from_metadata()
    {
        var (source, metadata) = Both("Shape");

        Attributes(source).ShouldBeEmpty();
        Attributes(metadata).ShouldBeEmpty();
    }

    /// <summary>To the rest of the symbol API a union is a sealed struct, not readonly or a record unless declared so.</summary>
    [Fact]
    public void A_union_is_a_sealed_struct_that_is_neither_readonly_nor_a_record()
    {
        var (source, _) = Both("Pet");

        source.TypeKind.ShouldBe(TypeKind.Struct);
        source.IsSealed.ShouldBeTrue();
        source.IsReadOnly.ShouldBeFalse();
        source.IsRecord.ShouldBeFalse();
    }
}
#endif
