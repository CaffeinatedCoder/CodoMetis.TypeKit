using CodoMetis.TypeKit.ClosedSets;
using CodoMetis.TypeKit.ValueObjects;

namespace CodoMetis.TypeKit.Generators.Probes;

/// <summary>The constants <see cref="ProbeNamed"/>'s names are written with.</summary>
public static class ProbeWire
{
    public const string Shipped = "shipped";
    public const string Prefix = "order";
}

/// <summary>
/// A closed set whose members declare their names with <c>[MemberName]</c> (issue 185), in each form an
/// attribute's argument takes, beside one member that keeps its field's name. <c>Awkward</c> holds what a
/// literal must escape, what JSON escapes, what a format string would read and what a URL encodes.
/// The last member is declared in <c>SplitProbes.cs</c>.
/// </summary>
public sealed partial class ProbeNamed : IClosedSet<ProbeNamed>
{
    public static readonly ProbeNamed Open = new();

    [MemberName("in-progress")]
    public static readonly ProbeNamed InProgress = new();

    [MemberName(ProbeWire.Shipped)]
    public static readonly ProbeNamed Shipped = new();

    [MemberName(ProbeWire.Prefix + "." + nameof(Cancelled))]
    public static readonly ProbeNamed Cancelled = new();

    [MemberName("say \"hi\" \\ a/b?c=d&e \u00e9\u4e2d\ud83d\ude00 {0} {{x}}")]
    public static readonly ProbeNamed Awkward = new();

    [MemberName("1")]
    public static readonly ProbeNamed One = new();

    [MemberName("class")]
    public static readonly ProbeNamed @default = new();
}

/// <summary>A nested set with declared names: its qualified name is the nesting chain and the declared name.</summary>
public static class ProbeParcel
{
    public sealed partial class Status : IClosedSet<Status>
    {
        [MemberName("sent")]
        public static readonly Status Sent = new();

        [MemberName("lost")]
        public static readonly Status Lost = new();
    }
}

/// <summary>
/// A fault set whose members declare their names: what a problem's <c>fault</c> and a validation error
/// carry is the declared name, and the field can be renamed.
/// </summary>
public sealed partial class ProbeNamedFault : IFaultSet<ProbeNamedFault>
{
    [MemberName("order.not-found")]
    public static readonly ProbeNamedFault NotFound = new(FaultKind.NotFound, "The order does not exist.");

    [MemberName("order.name-taken")]
    public static readonly ProbeNamedFault NameTaken = new(FaultKind.Conflict, "Another order has that name.");

    public static readonly ProbeNamedFault Locked = new(FaultKind.Forbidden, null);

    private ProbeNamedFault(FaultKind kind, string? description)
    {
        Kind = kind;
        Description = description;
    }

    public FaultKind Kind { get; }

    public string? Description { get; }
}

/// <summary>A value object over a set with declared names: it parses, prints and is written as the set is.</summary>
public readonly partial record struct ProbeNamedHolder : IValue<ProbeNamed>;

/// <summary>
/// A closed set with a member whose declared name is a lone surrogate, which has no UTF-8 form: no
/// <c>"..."u8</c> literal of it compiles, so its JSON read compares it as a string literal, and every
/// other member's as UTF-8 (#396).
/// </summary>
public sealed partial class ProbeUnpaired : IClosedSet<ProbeUnpaired>
{
    public static readonly ProbeUnpaired Paired = new();

    [MemberName("\ud800")]
    public static readonly ProbeUnpaired Unpaired = new();
}
