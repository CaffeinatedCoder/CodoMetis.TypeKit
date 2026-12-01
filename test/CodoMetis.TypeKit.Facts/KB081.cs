// C# 15's closed classes are the net11.0 run's (RoslynFacts.cs).
#if NET11_0_OR_GREATER
namespace CodoMetis.TypeKit.Facts;

/// <summary>
/// design/knowledge/KB-081: a closed class is abstract, its own assembly derives from it, and another assembly cannot
/// (CS9382); <c>[IsClosedType]</c> written by hand is refused (CS8335), so only the compiler marks a class closed.
/// </summary>
public sealed class KB081
{
    private const string Library =
        """
        namespace Lib;
        public closed class Shape;
        public sealed class Circle : Shape;
        public closed record Animal;
        public sealed record Bird : Animal;
        """;

    [Fact]
    public void A_closed_class_is_abstract_and_its_own_assembly_derives_from_it()
    {
        var library = Roslyn.Compile("Lib", Library);

        Roslyn.Errors(library).ShouldBeEmpty();
        library.GetTypeByMetadataName("Lib.Shape")!.IsAbstract.ShouldBeTrue();
        library.GetTypeByMetadataName("Lib.Animal")!.IsAbstract.ShouldBeTrue();
    }

    [Fact]
    public void Another_assembly_cannot_derive_from_a_closed_class_or_record()
    {
        var consumer = Roslyn.Compile(
            "Use",
            """
            public sealed class Square : Lib.Shape;
            public sealed record Fish : Lib.Animal;
            """,
            Roslyn.Emit(Roslyn.Compile("Lib", Library)));

        Roslyn.Errors(consumer).ShouldBe(["CS9382", "CS9382"]);
    }

    [Fact]
    public void The_attribute_written_by_hand_is_refused()
    {
        var written = Roslyn.Compile("Written", "[System.Runtime.CompilerServices.IsClosedType] public abstract class Hand;");

        Roslyn.Errors(written).ShouldBe(["CS8335"]);
    }
}
#endif
