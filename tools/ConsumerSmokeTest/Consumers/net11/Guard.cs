using System.Runtime.CompilerServices;
using CodoMetis.TypeKit;
using CodoMetis.TypeKit.ValueObjects;

// A woven project: the generators weave PetId, so Metalama compiles this file and runs CMTK0010 on what it wove, in
// the compiler it brings (decision 142). Below it, the Analyzers README's block on unions and closed classes, as written
// there: each accepted use stays silent, each breach is reported once.
public readonly partial record struct PetId : IValue<Guid>;

public sealed record Cat;
public sealed record Dog;
public union Pet(Cat, Dog);
public struct Boxed : IUnion { public object? Value => null; }   // IUnion is in System.Runtime.CompilerServices

public closed record Shape;
public sealed record Circle(double Radius) : Shape;

public sealed class Cases<[UnionType] TUnion> { }            // a switch over TUnion covers every case
public sealed class Variants<[ClosedHierarchy] TRoot> { }    // a switch over TRoot covers every subtype

public static class Kinds
{
    public static Cases<Pet> Pets = new();
    public static Cases<Boxed> Boxes = new();                // CMTK0010: Boxed is not a union
    public static Variants<Shape> Shapes = new();
    public static Variants<Circle> Circles = new();          // CMTK0010: Circle is not a closed class or record
}
