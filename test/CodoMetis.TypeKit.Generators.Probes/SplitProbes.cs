namespace CodoMetis.TypeKit.Generators.Probes;

/// <summary>The second part of <see cref="ProbeSplit"/>, in its own file: its member's field initializer runs apart from the first part's.</summary>
public sealed partial class ProbeSplit
{
    public static readonly ProbeSplit Second = new();
}

/// <summary>The second part of <see cref="ProbeNamed"/>: a name declared in another file than the set's first member.</summary>
public sealed partial class ProbeNamed
{
    [CodoMetis.TypeKit.ClosedSets.MemberName("returned")]
    public static readonly ProbeNamed SentBack = new();
}
