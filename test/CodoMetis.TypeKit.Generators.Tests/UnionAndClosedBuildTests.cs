#if NET11_0_OR_GREATER
namespace CodoMetis.TypeKit.Generators.Tests;

/// <summary>
/// A C# 15 union or a <c>closed</c> class that declares a TypeKit contract is refused with a reason that names the shape
/// (issue 223). A union was told to be partial, a record and readonly (CMTK1000 to CMTK1002), which no union can be, and
/// Metalama then failed introducing the field (LAMA0555) and crashed (LAMA0041). A closed class is abstract without
/// saying so, and was refused as abstract (CMTK1022) or as unsealed (CMTK1014) with no word of <c>closed</c>.
/// </summary>
/// <remarks>
/// In a <c>net11.0</c> consumer of its own, which compiles at C# 15, the SDK's default there; on the <c>net11.0</c> test
/// run only, since the consumer is the same whichever runtime runs the test.
/// </remarks>
public sealed class UnionAndClosedBuildTests(UnionAndClosedBuildTests.Consumer consumer) : IClassFixture<UnionAndClosedBuildTests.Consumer>
{
    private const string UnionReason =
        "cannot be generated as a value object: it is a union, which has a Value of its own, the case it holds, and no field to keep a wrapped value in; declare a readonly partial record struct that wraps the union, or make the value object one of the union's cases.";

    [Theory]
    [InlineData("UnionVo")]
    [InlineData("PartialUnionVo")]
    [InlineData("ValidatedUnionVo")]
    [InlineData("AttributedUnionVo")]
    public void A_union_that_declares_a_marker_is_refused_as_a_union(string type) =>
        consumer.Errors.ShouldContain(error => error.Id == "CMTK1005" && error.Message.StartsWith($"'{type}' {UnionReason}"), consumer.Output);

    /// <summary>The reason is the union, not the keywords no union can carry.</summary>
    [Theory]
    [InlineData("UnionVo")]
    [InlineData("PartialUnionVo")]
    [InlineData("ValidatedUnionVo")]
    [InlineData("AttributedUnionVo")]
    public void A_union_is_not_told_to_be_partial_a_record_or_readonly(string type) =>
        consumer.Errors.ShouldNotContain(error => (error.Id == "CMTK1000" || error.Id == "CMTK1001" || error.Id == "CMTK1002") && error.Message.StartsWith($"'{type}'"), consumer.Output);

    [Theory]
    [InlineData("ClosedVo")]
    [InlineData("ClosedValidatedVo")]
    public void A_closed_class_that_declares_a_marker_is_refused_as_closed(string type) =>
        consumer.Errors.ShouldContain(error => error.Id == "CMTK1022"
                                            && error.Message.StartsWith($"'{type}' is closed, and C#'s closed modifier makes a class abstract, so it is not generated")
                                            && error.Message.Contains("Declare the marker on each sealed type derived from it, or wrap it in a value object of its own"), consumer.Output);

    /// <summary>An abstract class is refused as before, beside the closed ones.</summary>
    [Fact]
    public void An_abstract_class_is_still_refused_as_abstract() =>
        consumer.Errors.ShouldContain(error => error.Id == "CMTK1022" && error.Message.StartsWith("'AbstractVo' is abstract, so it is not generated") && error.Message.Contains("Declare the marker on a sealed type."), consumer.Output);

    [Fact]
    public void A_closed_class_that_declares_a_closed_set_is_refused_as_closed() =>
        consumer.Errors.ShouldContain(error => error.Id == "CMTK1014"
                                            && error.Message.StartsWith("'ClosedSet' is a closed set and must be declared sealed, so it is not generated: C#'s closed modifier makes a class abstract")
                                            && error.Message.Contains("declare it 'sealed partial class' instead of 'closed'"), consumer.Output);

    /// <summary>No aspect failed on these declarations: every error is a refusal, or C#'s own for the set left unimplemented.</summary>
    [Fact]
    public void Every_error_is_one_of_the_intended_ones() =>
        consumer.Errors.Select(error => error.Id).Distinct().Order().ShouldBe(["CMTK1005", "CMTK1014", "CMTK1015", "CMTK1022", "CS0535"], ignoreOrder: false, customMessage: consumer.Output);

    /// <summary>The consumer, built once per test run.</summary>
    public sealed class Consumer : IAsyncLifetime
    {
        private const string Declarations =
            """
            using System.Runtime.CompilerServices;
            using CodoMetis.TypeKit;
            using CodoMetis.TypeKit.ClosedSets;
            using CodoMetis.TypeKit.ValueObjects;

            namespace Consumer;

            public enum Fault { Refused }

            public union UnionVo(int, string) : IValue<int>;

            public partial union PartialUnionVo(int, string) : IValue<int>;

            public partial union ValidatedUnionVo(int, string) : IValidatedValue<ValidatedUnionVo, int, Fault>
            {
                public static Result<ValidatedUnionVo, Fault> Create(int value) => new ValidatedUnionVo(value);
            }

            // The attribute form of a union: a struct with [Union], a constructor per case and a Value.
            [Union]
            public readonly partial struct AttributedUnionVo : IValue<int>, IUnion
            {
                public AttributedUnionVo(int value) => Value = value;

                public AttributedUnionVo(string value) => Value = value;

                public object? Value { get; }
            }

            public closed partial record ClosedVo : IValue<string>;

            public closed partial record ClosedValidatedVo : IValidatedValue<ClosedValidatedVo, string, Fault>
            {
                public static Result<ClosedValidatedVo, Fault> Create(string value) => Result.Error(Fault.Refused);
            }

            public abstract partial record AbstractVo : IValue<string>;

            public closed partial class ClosedSet : IClosedSet<ClosedSet>;
            """;

        private readonly string _directory = Path.Combine(BuildOutcomeTests.Consumer.RepositoryRoot(), "artifacts", $"consumer-{Guid.NewGuid():N}");

        public IReadOnlyList<BuildOutcomeTests.Diagnostic> Errors { get; private set; } = [];

        public string Output { get; private set; } = "";

        public async ValueTask InitializeAsync() =>
            (Output, Errors) = await BuildOutcomeTests.Consumer.Build(_directory, new Dictionary<string, string> { ["Declarations.cs"] = Declarations }, targetFramework: "net11.0");

        public ValueTask DisposeAsync()
        {
            if (Directory.Exists(_directory)) Directory.Delete(_directory, recursive: true);
            return ValueTask.CompletedTask;
        }
    }
}
#endif
