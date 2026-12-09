using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace CodoMetis.TypeKit.Analyzers;

/// <summary>
/// CMTK0003 on tasks held in a local or a private field, alone or in an array or a list, that nothing reads
/// but a <c>Task.WhenAny</c>, a <c>Task.WhenEach</c> or a <c>Task.WaitAny</c> that loses what it returns.
/// </summary>
/// <remarks>
/// <para>
/// <c>var first = service.LoadAsync(); var second = service.LoadAsync(); await Task.WhenAny(first, second);</c>
/// completes with one of the tasks and drops it, so neither result is seen. 2.3.0 made a <c>WhenAny</c> of held
/// tasks silent, since the caller still holds them (#159); that is true only where the caller reads them again.
/// </para>
/// <para>
/// A held task is reported when every value written into its local or field is a task the body made, a call
/// that returns a task of a result or an assertion of CodoMetis.TypeKit.Testing, an array or a list of them, so
/// nothing else holds it; and when every read of it is such a write (an assignment, <c>Add</c>, an element set)
/// or an argument of a combinator that loses what it returns: one dropped as a statement, awaited as one,
/// converted to a plain <c>Task</c> or waited for with <c>Wait</c>, a <c>WhenEach</c> drained by a loop that
/// never reads its variable, and <c>WaitAny</c> in any use, which returns only an index. A task read anywhere
/// else, awaited later, discarded with <c>_ =</c>, or read through a winner that is used, is silent. A field is
/// read only where its type is declared once, in the file of the combinator, so every read is in sight.
/// </para>
/// <para>
/// CMTK0003 is an Error, and decision 34 keeps an Error from reporting more of what 2.3.0 code can write
/// within 2.x. This form reports under the same id at Warning (design/adr/0155): a minor version may teach a
/// Warning a form, and <c>dotnet_diagnostic.CMTK0003.severity</c> sets both.
/// </para>
/// </remarks>
public sealed partial class IgnoredOutcomeAnalyzer
{
    // RS2001: release tracking knows one severity per id, and CMTK0003's is Error. This form is the id's Warning,
    // a second descriptor, which design/adr/0155 decides and the Analyzers README's table states beside the Error.
#pragma warning disable RS2001
    private static readonly DiagnosticDescriptor HeldRule = new(
        DiagnosticIds.IgnoredOutcome,
        title: "Result or Option ignored",
        messageFormat: "The {0} of the task held in '{1}' is never seen: nothing reads that task but '{2}', which hands it to nobody. Await the task, or discard it with '_ =' if nothing depends on it.",
        category: "Usage",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "A task of a Result or an Option, or an assertion's task, held in a variable or a field and read only by a Task.WhenAny, Task.WhenEach or Task.WaitAny that loses what it returns, is never observed: its outcome is gone. Await the task, use the winner, or assign the task to '_' to make an intended drop explicit.",
        helpLinkUri: DiagnosticIds.HelpLink(DiagnosticIds.IgnoredOutcome)
    );
#pragma warning restore RS2001

    private const string AssertionFailure = "assertion failure";

    private static void AnalyzeHeld(OperationAnalysisContext context, TypeKitSymbols symbols, Tasks tasks)
    {
        var combinator = (IInvocationOperation)context.Operation;

        if (!tasks.ObservesNothing(combinator.TargetMethod) || !LosesWhatItReturns(combinator, tasks)) return;

        var held = new List<(IOperation Reference, ISymbol Storage)>();

        foreach (var argument in combinator.Arguments)
        foreach (var element in Elements(argument.Value))
        {
            ISymbol? storage = tasks.PassedOn(element) switch
            {
                ILocalReferenceOperation { IsDeclaration: false, Local: var local }                  => local,
                IFieldReferenceOperation { Field: { DeclaredAccessibility: Accessibility.Private } field } => field,
                _                                                                                       => null,
            };

            if (storage is not null)
            {
                if (!held.Any(each => SymbolEqualityComparer.Default.Equals(each.Storage, storage))) held.Add((tasks.PassedOn(element), storage));
                continue;
            }

            // Task.WhenAny(held, service.LoadAsync()): a task the statement made is the rule's Error, reported there.
            if (Producers(element, tasks).Any(call => tasks.PendingOutcome(call.Type, symbols) is not null || IsPendingAssertion(call.TargetMethod, tasks))
             || MadeAssertions(element, tasks).Any())
                return;
        }

        foreach (var (reference, storage) in held)
        {
            if (LostOutcome(storage, reference, symbols, tasks) is not { } outcome) continue;

            context.Report(Diagnostic.Create(HeldRule, reference.Syntax.GetLocation(), outcome, storage.Name, combinator.TargetMethod.Name));
        }
    }

    /// <summary>
    /// What a task held in <paramref name="storage"/> loses, or <see langword="null"/> where it is seen: every read of
    /// the storage writes into it or hands it to a combinator that loses it, and every value written into it is a
    /// task the body made (<see cref="Makes"/>).
    /// </summary>
    private static string? LostOutcome(ISymbol storage, IOperation at, TypeKitSymbols symbols, Tasks tasks)
    {
        var (type, references, initializer) = storage switch
        {
            ILocalSymbol local => (local.Type, LocalReferences(local, at, out var value), value),
            IFieldSymbol field => (field.Type, FieldReferences(field, at, out var value), value),
            _                  => (null, null, null),
        };

        if (references is null) return null;

        var written = new List<IOperation>();
        if (initializer is not null) written.Add(initializer);

        foreach (var reference in references)
        {
            if (Lost(reference, tasks) is not { } values) return null;

            written.AddRange(values);
        }

        if (written.Count == 0 || !written.All(value => Makes(value, symbols, tasks))) return null;

        return tasks.PendingOutcome(type, symbols)
            ?? tasks.PendingOutcome(tasks.ElementOfSequence(type), symbols)
            ?? (written.Any(value => value.DescendantsAndSelf().OfType<IInvocationOperation>().Any(call => IsPendingAssertion(call.TargetMethod, tasks))) ? AssertionFailure : null);
    }

    /// <summary>Every reference to <paramref name="local"/> in the body it is declared in, lambdas and local functions included, and its initializer.</summary>
    private static IReadOnlyList<IOperation>? LocalReferences(ILocalSymbol local, IOperation at, out IOperation? initializer)
    {
        var root = at;
        while (root.Parent is not null) root = root.Parent;

        initializer = null;
        var references = new List<IOperation>();

        foreach (var operation in root.DescendantsAndSelf())
        {
            switch (operation)
            {
                case ILocalReferenceOperation reference when SymbolEqualityComparer.Default.Equals(reference.Local, local):
                    references.Add(reference);
                    break;
                case IVariableDeclaratorOperation declarator when SymbolEqualityComparer.Default.Equals(declarator.Symbol, local):
                    initializer = declarator.Initializer?.Value;
                    break;
            }
        }

        return references;
    }

    /// <summary>
    /// Every reference to the private <paramref name="field"/>, and its initializer, where its type is declared once,
    /// in the file being analysed: every read of it is then in that declaration. <see langword="null"/> otherwise, or
    /// where a name binds to it with no operation to judge, as <c>nameof</c> does.
    /// </summary>
    private static IReadOnlyList<IOperation>? FieldReferences(IFieldSymbol field, IOperation at, out IOperation? initializer)
    {
        initializer = null;

        var declarations = field.ContainingType.DeclaringSyntaxReferences;
        if (declarations.Length != 1 || declarations[0] is not { } declaration || declaration.SyntaxTree != at.Syntax.SyntaxTree || at.SemanticModel is not { } model) return null;

        var references = new List<IOperation>();

        foreach (var name in declaration.GetSyntax().DescendantNodes().OfType<IdentifierNameSyntax>())
        {
            if (name.Identifier.ValueText != field.Name) continue;

            SyntaxNode node = name.Parent is MemberAccessExpressionSyntax access && access.Name == name ? access : name;

            if (model.GetOperation(node) is IFieldReferenceOperation reference && SymbolEqualityComparer.Default.Equals(reference.Field, field))
                references.Add(reference);
            else if (SymbolEqualityComparer.Default.Equals(model.GetSymbolInfo(name).Symbol, field))
                return null;
        }

        if (field.DeclaringSyntaxReferences.Length == 1 && field.DeclaringSyntaxReferences[0].GetSyntax() is VariableDeclaratorSyntax { Initializer.Value: { } value })
            initializer = model.GetOperation(value);

        return references;
    }

    /// <summary>
    /// The values a read of a storage writes into it, an assignment's, an element's or an <c>Add</c>'s; none where the
    /// read hands the task to a combinator that loses it; <see langword="null"/> where the read may observe it.
    /// </summary>
    private static IReadOnlyList<IOperation>? Lost(IOperation reference, Tasks tasks)
    {
        switch (reference.Parent)
        {
            case ISimpleAssignmentOperation assignment when ReferenceEquals(assignment.Target, reference):
                return [assignment.Value];

            // tasks[i] = service.LoadAsync(), on an array or through a list's indexer.
            case IArrayElementReferenceOperation element when ReferenceEquals(element.ArrayReference, reference):
                return element.Parent is ISimpleAssignmentOperation stored && ReferenceEquals(stored.Target, element) ? [stored.Value] : null;
            case IPropertyReferenceOperation { Property.IsIndexer: true } indexer when ReferenceEquals(indexer.Instance, reference):
                return indexer.Parent is ISimpleAssignmentOperation set && ReferenceEquals(set.Target, indexer) ? [set.Value] : null;

            case IInvocationOperation { TargetMethod.Name: "Add" or "AddRange" or "Insert" or "InsertRange" } add when ReferenceEquals(add.Instance, reference):
                return [.. add.Arguments.Where(argument => tasks.HoldsTasks(argument.Parameter?.Type)).Select(argument => argument.Value)];
        }

        return LosingCombinator(reference, tasks) is not null ? [] : null;
    }

    /// <summary>
    /// The <c>WhenAny</c>, <c>WhenEach</c> or <c>WaitAny</c> that <paramref name="reference"/> is an argument or an
    /// element of an argument of, through conversions and <c>ConfigureAwait</c> or <c>WaitAsync</c>, when it loses
    /// what it returns (<see cref="LosesWhatItReturns"/>).
    /// </summary>
    private static IInvocationOperation? LosingCombinator(IOperation reference, Tasks tasks)
    {
        for (var current = reference; ;)
        {
            switch (current.Parent)
            {
                case IConversionOperation { IsImplicit: true } or IArrayInitializerOperation or IArrayCreationOperation or ICollectionExpressionOperation:
                    current = current.Parent;
                    continue;
                case IInvocationOperation call when ReferenceEquals(call.Instance, current) && tasks.PassesOn(call):
                    current = call;
                    continue;
                case IArgumentOperation { Parent: IInvocationOperation combinator } when tasks.ObservesNothing(combinator.TargetMethod) && LosesWhatItReturns(combinator, tasks):
                    return combinator;
                default:
                    return null;
            }
        }
    }

    /// <summary>
    /// Whether nobody receives what <paramref name="combinator"/> returns, so the tasks it was given are seen nowhere
    /// through it: <c>WaitAny</c>'s index never is; a <c>WhenAny</c> or a <c>WhenEach</c> dropped as a statement,
    /// awaited as one, converted to a plain <c>Task</c>, waited for with <c>Wait</c>, or read by a loop that never
    /// reads its variable, through <c>ConfigureAwait</c> and <c>WaitAsync</c>.
    /// </summary>
    private static bool LosesWhatItReturns(IInvocationOperation combinator, Tasks tasks)
    {
        if (combinator.TargetMethod.Name == "WaitAny") return true;

        for (IOperation current = combinator; ;)
        {
            switch (current.Parent)
            {
                case IInvocationOperation call when ReferenceEquals(call.Instance, current) && tasks.PassesOn(call):
                    current = call;
                    continue;
                case IExpressionStatementOperation:
                    return true;
                case IAwaitOperation awaited:
                    return awaited.Parent is IExpressionStatementOperation;
                case IInvocationOperation { TargetMethod: { IsStatic: false, Name: "Wait" } wait } call when ReferenceEquals(call.Instance, current):
                    return SymbolEqualityComparer.Default.Equals(wait.ContainingType, tasks.Plain);
                case IConversionOperation { IsImplicit: true } conversion when SymbolEqualityComparer.Default.Equals(conversion.Type, tasks.Plain):
                    return true;
                case IConversionOperation { IsImplicit: true, Parent: IForEachLoopOperation } conversion:
                    current = conversion;
                    continue;
                case IForEachLoopOperation { LoopControlVariable: IVariableDeclaratorOperation { Symbol: { Name: not "_" } variable } } loop when ReferenceEquals(loop.Collection, current):
                    return !loop.Body.Descendants().OfType<ILocalReferenceOperation>().Any(reference => SymbolEqualityComparer.Default.Equals(reference.Local, variable));
                default:
                    return false;
            }
        }
    }

    /// <summary>
    /// Whether <paramref name="value"/>, written into a storage, holds only tasks the body made, which nothing else
    /// holds: a call that returns a task of a result or an assertion's task, through <c>ConfigureAwait</c> or
    /// <c>WaitAsync</c>; an array, a collection expression or a new collection of them, or none; a sequence of them a
    /// call made; either branch of a <c>?:</c>, a <c>??</c> or a <c>switch</c>; <c>null</c> or <c>default</c>.
    /// </summary>
    private static bool Makes(IOperation value, TypeKitSymbols symbols, Tasks tasks) =>
        Unwrap(value) switch
        {
            ILiteralOperation or IDefaultValueOperation                    => true,
            IConditionalOperation { WhenTrue: var whenTrue, WhenFalse: { } whenFalse } => Makes(whenTrue, symbols, tasks) && Makes(whenFalse, symbols, tasks),
            ICoalesceOperation { Value: var first, WhenNull: var second }  => Makes(first, symbols, tasks) && Makes(second, symbols, tasks),
            ISwitchExpressionOperation chosen                              => chosen.Arms.All(arm => Makes(arm.Value, symbols, tasks)),
            IArrayCreationOperation { Initializer: var elements }          => elements is null || elements.ElementValues.All(element => Makes(element, symbols, tasks)),
            ICollectionExpressionOperation { Elements: var elements }      => elements.All(element => Makes(element, symbols, tasks)),
            IObjectCreationOperation { Initializer: var initializer }      => initializer is null || initializer.Initializers.All(add => add is IInvocationOperation { Arguments: var arguments } && arguments.All(argument => Makes(argument.Value, symbols, tasks))),
            IInvocationOperation call when tasks.PassesOn(call)            => call.Instance is { } instance && Makes(instance, symbols, tasks),
            IInvocationOperation call                                      => tasks.PendingOutcome(call.Type, symbols) is not null
                                                                           || IsPendingAssertion(call.TargetMethod, tasks)
                                                                           || tasks.SequenceOutcome(call.Type, symbols) is not null && MadeResults(call, symbols, tasks)
                                                                           || tasks.HoldsTasks(call.Type) && MadeAssertions(call, tasks).Any(),
            _                                                              => false,
        };
}
