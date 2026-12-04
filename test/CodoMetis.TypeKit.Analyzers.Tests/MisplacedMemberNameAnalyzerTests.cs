using CodoMetis.TypeKit.ClosedSets;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Testing;

namespace CodoMetis.TypeKit.Analyzers.Tests;

/// <summary>
/// CMTK0015: <c>[MemberName]</c> on a field of a type that is no closed set, where nothing reads it. Inside a
/// closed set the generators judge the attribute (CMTK1024), so the rule is silent there.
/// </summary>
public sealed class MisplacedMemberNameAnalyzerTests
{
    private static Task ShouldFlag(string source, params DiagnosticResult[] expected)
    {
        var test = new AnalyzerTest<MisplacedMemberNameAnalyzer>(source);
        test.ExpectedDiagnostics.AddRange(expected);
        return test.RunAsync(TestContext.Current.CancellationToken);
    }

    private static DiagnosticResult Cmtk0015(int location, string type, string field) =>
        new DiagnosticResult("CMTK0015", DiagnosticSeverity.Warning).WithLocation(location)
            .WithArguments(type, field, $"'{type}' is no closed set", $"remove the attribute, or declare '{type}' a closed set, a sealed partial class implementing IClosedSet<{type}>");

    private const string Set =
        """
        using CodoMetis.TypeKit.ClosedSets;

        public sealed partial class OrderStatus : IClosedSet<OrderStatus>
        {
            [{|#0:MemberName("open")|}] public static readonly OrderStatus Open = new();

            public string Name => "";
            public string QualifiedName => "";
            public static System.Collections.Generic.IReadOnlyList<OrderStatus> All => [];
            public static bool TryParse(string? name, out OrderStatus member) { member = Open; return false; }
        }
        """;

    /// <summary>
    /// Generators older than the attribute, beside a base package that has it, which NuGet allows: they name the
    /// member after its field without a word. Reported with the version found; the generators that read it, and
    /// a project with none (CMTK0002's), are silent.
    /// </summary>
    [Theory]
    [InlineData("2.3.1.0", "2.3.1")]
    [InlineData("2.0.0.0", "2.0.0")]
    [InlineData("2.4.0.0", null)]
    [InlineData("3.0.0.0", null)]
    [InlineData(null, null)]
    public Task In_a_closed_set_generators_older_than_the_attribute_are_reported(string? referenced, string? reported)
    {
        var test = new AnalyzerTest<MisplacedMemberNameAnalyzer>(reported is null ? Set.Replace("{|#0:", "").Replace("|}", "") : Set);
        if (referenced is not null) test.TestState.AdditionalReferences.Add(RealTypeKit.EmptyAssemblyNamed("CodoMetis.TypeKit.Generators", referenced));
        if (reported is not null)
            test.ExpectedDiagnostics.Add(new DiagnosticResult("CMTK0015", DiagnosticSeverity.Warning).WithLocation(0).WithArguments(
                "OrderStatus", "Open", $"this project references CodoMetis.TypeKit.Generators {reported}, which is older than the attribute",
                "update CodoMetis.TypeKit.Generators to 2.4.0 or later, the version of CodoMetis.TypeKit"));

        return test.RunAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public void The_descriptor_is_the_published_contract()
    {
        var rule = new MisplacedMemberNameAnalyzer().SupportedDiagnostics.ShouldHaveSingleItem();

        rule.Id.ShouldBe("CMTK0015");
        rule.DefaultSeverity.ShouldBe(DiagnosticSeverity.Warning, "a new rule in a minor version is never an Error (decision 34)");
        rule.IsEnabledByDefault.ShouldBeTrue();
        rule.HelpLinkUri.ShouldEndWith("README.md#cmtk0015");
    }

    /// <summary>The only name the rule knows is the package's own, and it is the real attribute's.</summary>
    [Fact]
    public void The_metadata_name_is_the_real_attribute_s() =>
        MisplacedMemberNameAnalyzer.MemberNameMetadataName.ShouldBe(typeof(MemberNameAttribute).FullName);

    /// <summary>Every kind of field the attribute can be written on, in every kind of type that is no closed set.</summary>
    [Fact]
    public Task The_attribute_on_a_field_of_a_type_that_is_no_closed_set_reports() =>
        ShouldFlag(
            """
            using CodoMetis.TypeKit.ClosedSets;

            public enum Status
            {
                Open,
                [{|#0:MemberName("in-progress")|}] InProgress,
            }

            public sealed class Plain
            {
                [{|#1:MemberName("a")|}] public static readonly Plain A = new();
                [{|#2:MemberNameAttribute("b")|}] public const string B = "b";
                [{|#3:CodoMetis.TypeKit.ClosedSets.MemberName("c")|}] private int _c;
                public int C => _c;
            }

            public struct Shape
            {
                [{|#4:MemberName("round")|}] public static readonly Shape Round = new();
            }

            public record Holder
            {
                [{|#5:MemberName("x")|}, System.Obsolete] public static readonly Holder X = new();
            }
            """,
            Cmtk0015(0, "Status", "InProgress"),
            Cmtk0015(1, "Plain", "A"),
            Cmtk0015(2, "Plain", "B"),
            Cmtk0015(3, "Plain", "_c"),
            Cmtk0015(4, "Shape", "Round"),
            Cmtk0015(5, "Holder", "X"));

    /// <summary>
    /// In a closed set the generators read the attribute and refuse what they cannot take (CMTK1024), on a
    /// member and on a field that is none; a set through a derived interface is a set too.
    /// </summary>
    [Fact]
    public Task The_attribute_in_a_closed_set_is_the_generators_to_judge() =>
        ShouldFlag(
            """
            using CodoMetis.TypeKit.ClosedSets;

            public sealed partial class OrderStatus : IClosedSet<OrderStatus>
            {
                [MemberName("open")] public static readonly OrderStatus Open = new();
                [MemberName("")] public static readonly OrderStatus Empty = new();
                [MemberName("x")] public const string Other = "o";

                public string Name => "";
                public string QualifiedName => "";
                public static System.Collections.Generic.IReadOnlyList<OrderStatus> All => [];
                public static bool TryParse(string? name, out OrderStatus member) { member = Open; return false; }
            }

            public sealed partial class OrderFault : IFaultSet<OrderFault>
            {
                [MemberName("not-found")] public static readonly OrderFault NotFound = new();

                public FaultKind Kind => FaultKind.NotFound;
                public string Name => "";
                public string QualifiedName => "";
                public static System.Collections.Generic.IReadOnlyList<OrderFault> All => [];
                public static bool TryParse(string? name, out OrderFault member) { member = NotFound; return false; }
            }
            """);

    /// <summary>Another attribute of the same simple name is not the package's, and a field without one is nothing.</summary>
    [Fact]
    public Task Another_attribute_of_that_name_is_silent() =>
        ShouldFlag(
            """
            namespace Other
            {
                [System.AttributeUsage(System.AttributeTargets.Field)]
                public sealed class MemberNameAttribute(string name) : System.Attribute { public string Name { get; } = name; }

                public enum Status { [MemberName("open")] Open, Closed }
            }
            """);
}
