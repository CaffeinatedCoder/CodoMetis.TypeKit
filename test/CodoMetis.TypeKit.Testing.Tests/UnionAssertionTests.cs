using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
#if NET11_0_OR_GREATER
using System.Runtime.CompilerServices;
#endif

namespace CodoMetis.TypeKit.Testing.Tests;

#if NET11_0_OR_GREATER
public sealed record NotFound(string Id);

public sealed record Conflict(string Id, int Version);

/// <summary>A union error, as a consumer declares one (issue 210).</summary>
public union OrderFault(NotFound, Conflict);

/// <summary>A union whose author wrote what it prints.</summary>
public union MaskedFault(NotFound, Conflict)
{
    public override string ToString() => "masked";
}

/// <summary>A union with a case that is a union.</summary>
public union StoreFault(OrderFault, TimeoutException);

/// <summary>A union with a nullable case.</summary>
public union CountOrText(int?, string);

/// <summary>A union written by hand: the assertion reads any <see cref="IUnion"/>, not only what the compiler writes.</summary>
public sealed class HandWrittenFault : IUnion
{
    public HandWrittenFault(NotFound value) => Value = value;

    public HandWrittenFault(Conflict value) => Value = value;

    public object? Value { get; }
}
#endif

/// <summary>
/// <c>ShouldBeCase&lt;TCase&gt;()</c> on <c>net11.0</c>: the case a C# 15 union must hold, handed back, and a failure that
/// names the expected case and the case found, never their content. A union error is asserted on through
/// <c>ShouldBeError()</c>, an option of a union through <c>ShouldBeSome()</c>. On <c>net10.0</c> the package has no such
/// member (decision 136): there is no union to assert on.
/// </summary>
public sealed class UnionAssertionTests
{
    private const string Secret = "s3cr3t-content";

#if NET11_0_OR_GREATER
    private static readonly Result<string, OrderFault> Missing = Result.Error<OrderFault>(new NotFound(Secret));
    private static readonly Result<OrderFault> Stale = Result.Error<OrderFault>(new Conflict(Secret, 3));

    [Fact]
    public void A_union_error_s_case_comes_back() => Missing.ShouldBeError().ShouldBeCase<NotFound>().Id.ShouldBe(Secret);

    [Fact]
    public void An_error_only_result_s_case_comes_back() => Stale.ShouldBeError().ShouldBeCase<Conflict>().Version.ShouldBe(3);

    [Fact]
    public void An_option_s_case_comes_back() =>
        Option.Some<OrderFault>(new Conflict(Secret, 4)).ShouldBeSome().ShouldBeCase<Conflict>().Version.ShouldBe(4);

    [Fact]
    public void Another_case_fails_naming_both_cases_and_neither_content()
    {
        var failure = Should.Throw<TypeKitAssertionException>(() => Missing.ShouldBeError().ShouldBeCase<Conflict>());

        failure.Message.ShouldBe("Expected the case Conflict, but the OrderFault is the case NotFound (its content is not printed).");
        failure.Message.ShouldNotContain(Secret);
    }

    /// <summary>A union's <c>default</c> holds no case, and the failure says so.</summary>
    [Fact]
    public void A_union_that_holds_no_case_fails() =>
        Should.Throw<TypeKitAssertionException>(() => default(OrderFault).ShouldBeCase<NotFound>())
              .Message.ShouldBe("Expected the case NotFound, but the OrderFault holds no case.");

    [Fact]
    public void A_type_the_case_is_matches_it() => Missing.ShouldBeError().ShouldBeCase<object>().ShouldBe(new NotFound(Secret));

    [Fact]
    public void A_nullable_case_is_asserted_as_its_value() => new CountOrText((int?)5).ShouldBeCase<int>().ShouldBe(5);

    [Fact]
    public void A_union_written_by_hand_is_read_through_IUnion()
    {
        var refused = new HandWrittenFault(new Conflict(Secret, 2));

        refused.ShouldBeCase<Conflict>().Version.ShouldBe(2);
        Should.Throw<TypeKitAssertionException>(() => refused.ShouldBeCase<NotFound>())
              .Message.ShouldBe("Expected the case NotFound, but the HandWrittenFault is the case Conflict (its content is not printed).");
        Should.Throw<ArgumentNullException>(() => ((HandWrittenFault)null!).ShouldBeCase<NotFound>()).ParamName.ShouldBe("union");
    }

    /// <summary>
    /// A failure that prints the error prints the case a union holds, as it prints an enum error's member: a union
    /// declares no <c>ToString()</c>, so the message named the union, which the outcome's name already says (#331).
    /// Both shapes of a result, and the error that was expected beside the one found.
    /// </summary>
    [Fact]
    public void A_failure_that_prints_the_error_prints_the_case_a_union_holds()
    {
        Should.Throw<TypeKitAssertionException>(() => Missing.ShouldBeSuccess())
              .Message.ShouldBe($"Expected a success, but the Result<String, OrderFault> is the error NotFound {{ Id = {Secret} }}.");
        Should.Throw<TypeKitAssertionException>(() => Stale.ShouldBeSuccess())
              .Message.ShouldBe($"Expected a success, but the Result<OrderFault> is the error Conflict {{ Id = {Secret}, Version = 3 }}.");
        Should.Throw<TypeKitAssertionException>(() => Missing.ShouldBeError(new Conflict("a", 1)))
              .Message.ShouldBe($"Expected the error Conflict {{ Id = a, Version = 1 }}, but the Result<String, OrderFault> is the error NotFound {{ Id = {Secret} }}.");
        Should.Throw<TypeKitAssertionException>(() => Stale.ShouldBeError(new NotFound("a")))
              .Message.ShouldBe($"Expected the error NotFound {{ Id = a }}, but the Result<OrderFault> is the error Conflict {{ Id = {Secret}, Version = 3 }}.");
    }

    /// <summary>
    /// Across what a union error is: written by hand as a class, holding a union, holding no case, which prints
    /// the union as before, and with a <c>ToString()</c> of its own, which is kept.
    /// </summary>
    [Fact]
    public void Each_kind_of_union_error_prints_its_case_or_what_its_author_wrote()
    {
        Result<HandWrittenFault> byHand = Result.Error(new HandWrittenFault(new NotFound("a")));
        Result<StoreFault> nested = Result.Error<StoreFault>(new OrderFault(new NotFound("a")));
        Result<OrderFault> noCase = Result.Error(default(OrderFault));
        Result<MaskedFault> masked = Result.Error<MaskedFault>(new NotFound(Secret));

        Should.Throw<TypeKitAssertionException>(() => byHand.ShouldBeSuccess())
              .Message.ShouldBe("Expected a success, but the Result<HandWrittenFault> is the error NotFound { Id = a }.");
        Should.Throw<TypeKitAssertionException>(() => nested.ShouldBeSuccess())
              .Message.ShouldBe("Expected a success, but the Result<StoreFault> is the error NotFound { Id = a }.");
        Should.Throw<TypeKitAssertionException>(() => noCase.ShouldBeSuccess())
              .Message.ShouldBe("Expected a success, but the Result<OrderFault> is the error CodoMetis.TypeKit.Testing.Tests.OrderFault.");
        Should.Throw<TypeKitAssertionException>(() => masked.ShouldBeSuccess())
              .Message.ShouldBe("Expected a success, but the Result<MaskedFault> is the error masked.");
    }

    /// <summary>A task's error is asserted on once awaited, through <c>ShouldBeError()</c>'s own form on the task.</summary>
    [Fact]
    public async Task A_task_s_union_error_is_asserted_once_awaited()
    {
        (await Task.FromResult(Missing).ShouldBeError()).ShouldBeCase<NotFound>().Id.ShouldBe(Secret);
        (await new ValueTask<Result<OrderFault>>(Stale).ShouldBeError()).ShouldBeCase<Conflict>().Version.ShouldBe(3);
    }

    /// <summary>Only a union has cases: the assertion does not bind to an error of any other type.</summary>
    [Fact]
    public void A_value_that_is_no_union_does_not_compile() =>
        Compile("""
            using CodoMetis.TypeKit;
            using CodoMetis.TypeKit.Testing;

            public static class Checks
            {
                public static string Assert(Result<int, string> result) => result.ShouldBeError().ShouldBeCase<string>();
            }
            """).ShouldContain(diagnostic => diagnostic.Id == "CS1929");

    [Fact]
    public void The_compilation_is_sound() =>
        Compile("""
            using System.Runtime.CompilerServices;
            using CodoMetis.TypeKit;
            using CodoMetis.TypeKit.Testing;

            public readonly struct Refusal(string reason) : IUnion
            {
                public object? Value { get; } = reason;
            }

            public static class Checks
            {
                public static string Assert(Result<int, Refusal> result) => result.ShouldBeError().ShouldBeCase<string>();
            }
            """).ShouldBeEmpty();
#else
    /// <summary>The <c>net10.0</c> asset has no union to assert on, so no such member: a call does not compile.</summary>
    [Fact]
    public void The_net10_asset_has_no_such_member() =>
        Compile("""
            using CodoMetis.TypeKit;
            using CodoMetis.TypeKit.Testing;

            public static class Checks
            {
                public static string Assert(Result<int, string> result) => result.ShouldBeError().ShouldBeCase<string>();
            }
            """).ShouldContain(diagnostic => diagnostic.Id == "CS1061");
#endif

    private static IReadOnlyList<Diagnostic> Compile(string source) =>
    [
        .. CSharpCompilation.Create(
                                "Consumer",
                                [CSharpSyntaxTree.ParseText(source, new CSharpParseOptions(LanguageVersion.CSharp14))],
                                References.Value,
                                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable))
                            .GetDiagnostics()
                            .Where(diagnostic => diagnostic.Severity >= DiagnosticSeverity.Warning),
    ];

    private static readonly Lazy<MetadataReference[]> References = new(() =>
    [
        .. ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
                                                                       .Append(typeof(Option<>).Assembly.Location)
                                                                       .Append(typeof(ResultAssertions).Assembly.Location)
                                                                       .Distinct(StringComparer.Ordinal)
                                                                       .Select(path => MetadataReference.CreateFromFile(path)),
    ]);
}
