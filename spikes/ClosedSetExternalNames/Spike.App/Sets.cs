using Spike.Generators;

namespace Spike.App;

public static class Wire
{
    public const string Shipped = "shipped";
    public const string Prefix  = "order";
}

/// <summary>Candidate A: every form an attribute argument takes, and one member without it.</summary>
public sealed partial class Status : INamedSet<Status>
{
    public static readonly Status Open = new();                                   // no declared name: the field's

    [MemberName("in-progress")]
    public static readonly Status InProgress = new();                             // a literal

    [MemberName(Wire.Shipped)]
    public static readonly Status Shipped = new();                                // a constant of another type

    [MemberName(Wire.Prefix + "." + nameof(Cancelled))]
    public static readonly Status Cancelled = new();                              // a constant expression

    [MemberName("say \"hi\" \\ back\nline two é中😀 {0} {{x}}")]
    public static readonly Status Awkward = new();                                // what a literal must escape, and what a format string would read

    [MemberName("""raw "text" here""")]
    public static readonly Status Raw = new();                                    // a raw string literal

    [MemberName("class")]
    public static readonly Status @default = new();                               // a keyword as the identifier, a keyword as the name
}

public sealed partial class Status
{
    [MemberName("returned")]
    public static readonly Status SentBack = new();                               // declared in another part
}

/// <summary>Candidates B and C: the name, or a key, as a constructor argument.</summary>
public sealed partial class Priority : INamedSet<Priority>, IKeyed<int>
{
    private Priority(int key, string label) { Key = key; Label = label; }

    public int    Key   { get; }
    public string Label { get; }

    public static readonly Priority Low    = new(1, "low");
    public static readonly Priority High   = new(Keys.High, Wire.Prefix + "-high");   // constants: the aspect sees their text
    public static readonly Priority Urgent = new(Keys.High, "low");                   // the same key and the same label as others: it compiles

    private static class Keys { public const int High = 2; }
}

#if REFUSED
public sealed partial class Refused1 : INamedSet<Refused1>
{
    [MemberName("")]    public static readonly Refused1 Empty = new();
    [MemberName(null!)] public static readonly Refused1 Null = new();
    [MemberName(" x")]  public static readonly Refused1 Padded = new();
}

public sealed partial class Refused2 : INamedSet<Refused2>
{
    public static readonly Refused2 Open = new();
    [MemberName("Open")] public static readonly Refused2 Opened = new();          // a declared name that is another member's field name
}

public sealed partial class Refused3 : INamedSet<Refused3>
{
    [MemberName("done")] public static readonly Refused3 Finished = new();
    [MemberName("DONE")] public static readonly Refused3 Completed = new();       // differs only in case
}

public sealed partial class Allowed : INamedSet<Allowed>
{
    [MemberName("Second")] public static readonly Allowed First = new();          // swapped names: each name is still one member's
    [MemberName("First")]  public static readonly Allowed Second = new();
}
#endif
