using CodoMetis.TypeKit.Analyzers.Tests.Variants;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Testing;

namespace CodoMetis.TypeKit.Analyzers.Tests;

/// <summary>
/// CMTK0003's Warning over <see cref="HeldTaskShapes"/> (#401): a task held in a local, a private field, an array or a
/// list, made by the body and read by nothing but a <c>WhenAny</c>, a <c>WhenEach</c> or a <c>WaitAny</c> that loses what
/// it returns, is reported at its reference in the combinator; a task read again, from elsewhere, or behind a winner
/// that is used is not.
/// </summary>
public sealed class HeldTaskVariantTests
{
    public static TheoryData<string, string> Cases()
    {
        var cases = new TheoryData<string, string>();
        foreach (var call in HeldTaskShapes.Calls)
        foreach (var storage in HeldTaskShapes.Storages)
            cases.Add(call.Name, storage.Name);

        return cases;
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public Task A_held_task_nothing_else_reads_is_reported_and_a_seen_one_never(string name, string shape)
    {
        var call    = HeldTaskShapes.Calls.Single(candidate => candidate.Name == name);
        var storage = HeldTaskShapes.Storages.Single(candidate => candidate.Name == shape);
        var (source, expected) = HeldTaskShapes.Use(call, storage);

        var test = new AnalyzerTest<IgnoredOutcomeAnalyzer>(source);
        test.TestBehaviors = VariantSweep.Behaviors;
        test.TestState.Sources.Add(("Declarations.cs", HeldTaskShapes.Declarations));
        test.TestState.AdditionalReferences.Add(RealTesting.Reference);
        test.ExpectedDiagnostics.AddRange(
            expected.Select((message, location) =>
                new DiagnosticResult("CMTK0003", DiagnosticSeverity.Warning).WithLocation(location).WithArguments(message.Arguments)));

        return test.RunAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>Every axis reaches the sweep, and each storage the body fills has a case that reports and one that keeps it.</summary>
    [Fact]
    public void Every_shape_makes_a_case()
    {
        var call = HeldTaskShapes.Calls[0];

        foreach (var storage in HeldTaskShapes.Storages)
        {
            var (source, expected) = HeldTaskShapes.Use(call, storage);

            if (storage.FirstLost || storage.SecondLost && !storage.IsCollection) expected.ShouldNotBeEmpty($"{storage}: nothing is expected to be reported.");
            else expected.ShouldBeEmpty($"{storage}: a storage the body did not fill alone is reported.");

            foreach (var followUp in HeldTaskShapes.FollowUps)
                source.ShouldContain($", {followUp.Name}\n", customMessage: $"{storage}: no case is {followUp}.");
        }

        var sources = HeldTaskShapes.Storages.Select(storage => HeldTaskShapes.Use(call, storage).Source).ToList();

        foreach (var combinator in HeldTaskShapes.Combinators)
            sources.ShouldContain(source => source.Contains($", {combinator.Name}, ", StringComparison.Ordinal), $"No case gives the tasks to {combinator}.");

        foreach (var use in HeldTaskShapes.Uses)
            sources.ShouldContain(source => source.Contains($", {use.Name}, ", StringComparison.Ordinal), $"No case is {use}.");
    }
}
