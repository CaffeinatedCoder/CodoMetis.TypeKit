namespace CodoMetis.TypeKit.Analyzers.Tests.Variants;

/// <summary>A task a held storage is filled with.</summary>
/// <param name="Name">What the task is, as a test case names it.</param>
/// <param name="Type">The task's type, which the storage is declared as.</param>
/// <param name="Call">A call that makes the task, written on the run method's parameters.</param>
/// <param name="Foreign">A task of the same type the body did not make: the run method's parameter.</param>
/// <param name="Outcome">What the Warning says is lost.</param>
public sealed record HeldCall(string Name, string Type, string Call, string Foreign, string Outcome)
{
    public override string ToString() => Name;
}

/// <summary>Where the tasks are held.</summary>
/// <param name="Name">What the storage is, as a test case names it.</param>
/// <param name="Members">Members of the case's class: the fields, and a <c>Start</c> method that fills them.</param>
/// <param name="Declare">The run method's statements that fill the storage.</param>
/// <param name="First">The storage of the first task, or the collection that holds both.</param>
/// <param name="Second">The storage of the second task, or <see langword="null"/> where <paramref name="First"/> holds both.</param>
/// <param name="FirstLost">Whether the first storage's tasks are the body's own, which nothing else holds.</param>
/// <param name="SecondLost">Whether the second storage's task is the body's own.</param>
/// <param name="IsArray">Whether the collection is an array, which <c>Task.WaitAny</c> takes.</param>
/// <param name="Partial">Whether the case's class is declared in two parts, so a field's reads are not all in sight.</param>
public sealed record HeldStorage(
    string Name,
    string Members,
    string Declare,
    string First,
    string? Second,
    bool FirstLost = true,
    bool SecondLost = true,
    bool IsArray = false,
    bool Partial = false)
{
    public bool IsCollection => Second is null;

    public override string ToString() => Name;
}

/// <summary>A combinator the held tasks are given to.</summary>
/// <param name="Name">What the combinator is, as a test case names it.</param>
/// <param name="Expression"><c>{a}</c> and <c>{b}</c> are the two storages, <c>{t}</c> the collection; the first occurrence of each is where the Warning is reported.</param>
/// <param name="Method">The combinator the message names.</param>
/// <param name="Value">What the combinator returns.</param>
/// <param name="ArrayOnly">Whether only an array binds to it.</param>
public sealed record HeldCombinator(string Name, string Expression, string Method, FormValue Value = FormValue.Task, bool ArrayOnly = false)
{
    public bool OfCollection => Expression.Contains("{t}", StringComparison.Ordinal);

    public override string ToString() => Name;
}

/// <summary>What the statement does with what the combinator returns.</summary>
/// <param name="Name">What the use is, as a test case names it.</param>
/// <param name="Statement"><c>{c}</c> is the combinator.</param>
/// <param name="Loses">Whether nobody receives what the combinator returns.</param>
/// <param name="Value">What the use takes.</param>
public sealed record HeldUse(string Name, string Statement, bool Loses, FormValue Value = FormValue.Task)
{
    public override string ToString() => Name;
}

/// <summary>What the body does with the storages after the combinator.</summary>
/// <param name="Name">What the follow-up is, as a test case names it.</param>
/// <param name="Two">The statements for two storages: <c>{a}</c> and <c>{b}</c>.</param>
/// <param name="Collection">The statements for a collection, <c>{t}</c>.</param>
/// <param name="ReadsFirst">Whether it reads the first storage, or the collection.</param>
/// <param name="ReadsSecond">Whether it reads the second storage.</param>
public sealed record HeldFollowUp(string Name, string Two, string Collection, bool ReadsFirst, bool ReadsSecond)
{
    public override string ToString() => Name;
}

/// <summary>
/// The variant catalogue for CMTK0003's Warning on held tasks (#401, design/adr/0155): tasks held in locals, private
/// fields, an array or a list, given to <c>Task.WhenAny</c>, <c>Task.WhenEach</c> or <c>Task.WaitAny</c> through each
/// overload, used or not, and read again or not.
/// </summary>
/// <remarks>
/// A held task is lost when every value in its storage is a task the body made and nothing reads it but a combinator
/// that loses what it returns. The silent rows: a task from a parameter, a field that is not private or whose class is
/// declared in two parts, a winner awaited, the combinator discarded, a task awaited after it.
/// </remarks>
public static class HeldTaskShapes
{
    public const string Declarations =
        """
        using System.Threading.Tasks;
        using CodoMetis.TypeKit;

        public enum Fault { Refused }

        public sealed class Service
        {
            public Task<Result<int, Fault>> LoadAsync() => Task.FromResult<Result<int, Fault>>(1);

            public Task<Option<int>> FindAsync() => Task.FromResult(Option.Some(1));
        }

        """;

    public static IReadOnlyList<HeldCall> Calls { get; } =
    [
        new("a Task of a Result", "Task<Result<int, Fault>>", "service.LoadAsync()", "result", "Result"),
        new("a Task of an Option", "Task<Option<int>>", "service.FindAsync()", "option", "Option"),
        new("ShouldBeNone on a Task", "Task", "option.ShouldBeNone()", "plain", "assertion failure"),
        new("ShouldBeNone on a ValueTask", "Task", "optionValue.ShouldBeNone()", "plain", "assertion failure"),
        new("ShouldBeSome on a Task", "Task<int>", "option.ShouldBeSome()", "count", "assertion failure"),
    ];

    public static IReadOnlyList<HeldStorage> Storages { get; } =
    [
        new("two locals", "", "var first = {call};\n        var second = {call};", "first", "second"),
        new("two locals assigned after they are declared", "", "{T} first;\n        {T} second;\n        first = {call};\n        second = {call};", "first", "second"),
        new("two locals of a ?: and a switch", "", "var first = choose ? {call} : null;\n        var second = choose switch { true => {call}, false => null };", "first", "second"),
        new("a local from a parameter, and a ?? of it", "", "var first = {foreign};\n        var second = first ?? {call};", "first", "second", FirstLost: false, SecondLost: false),
        new("a local from a parameter beside one made", "", "var first = {foreign};\n        var second = {call};", "first", "second", FirstLost: false),
        new("two locals filled by out", "", "Fill(out var first, out var second, {call}, {call});", "first", "second", FirstLost: false, SecondLost: false),
        new("two private fields", "private {T} _first;\n    private {T} _second;\n    public void Start(Service service, Task<Option<int>> option, ValueTask<Option<int>> optionValue) { _first = {call}; _second = {call}; }", "", "_first", "_second"),
        new("two private fields through this", "private {T} _first;\n    private {T} _second;\n    public void Start(Service service, Task<Option<int>> option, ValueTask<Option<int>> optionValue) { this._first = {call}; this._second = {call}; }", "", "this._first", "this._second"),
        new("two private static fields", "private static {T} _first;\n    private static {T} _second;\n    public static void Start(Service service, Task<Option<int>> option, ValueTask<Option<int>> optionValue) { _first = {call}; _second = {call}; }", "", "_first", "_second"),
        new("two internal fields", "internal {T} _first;\n    internal {T} _second;\n    public void Start(Service service, Task<Option<int>> option, ValueTask<Option<int>> optionValue) { _first = {call}; _second = {call}; }", "", "_first", "_second", FirstLost: false, SecondLost: false),
        new("two private fields of a partial class", "private {T} _first;\n    private {T} _second;\n    public void Start(Service service, Task<Option<int>> option, ValueTask<Option<int>> optionValue) { _first = {call}; _second = {call}; }", "", "_first", "_second", FirstLost: false, SecondLost: false, Partial: true),
        new("a local array", "", "var tasks = new[] { {call}, {call} };", "tasks", null, IsArray: true),
        new("a local array of a collection expression", "", "{T}[] tasks = [{call}, {call}];", "tasks", null, IsArray: true),
        new("a local array set by index", "", "var tasks = new {T}[2];\n        tasks[0] = {call};\n        tasks[1] = {call};", "tasks", null, IsArray: true),
        new("a local list built with Add", "", "var tasks = new List<{T}>();\n        tasks.Add({call});\n        tasks.Add({call});", "tasks", null),
        new("a local list with an initializer", "", "var tasks = new List<{T}> { {call}, {call} };", "tasks", null),
        new("a local list a Select made", "", "var tasks = Enumerable.Range(0, 2).Select(_ => {call}).ToList();", "tasks", null),
        new("a local list of a parameter's tasks", "", "var tasks = new List<{T}> { {foreign}, {foreign} };", "tasks", null, FirstLost: false),
        new("a local list given an array it did not make", "", "var tasks = new List<{T}>();\n        tasks.AddRange(given);", "tasks", null, FirstLost: false),
        new("a private field list", "private readonly List<{T}> _tasks = new();\n    public void Start(Service service, Task<Option<int>> option, ValueTask<Option<int>> optionValue) { _tasks.Add({call}); _tasks.Add({call}); }", "", "_tasks", null),
    ];

    public static IReadOnlyList<HeldCombinator> Combinators { get; } =
    [
        new("WhenAny of two", "Task.WhenAny({a}, {b})", "WhenAny"),
        new("WhenAny of an array", "Task.WhenAny(new[] { {a}, {b} })", "WhenAny"),
        new("WhenAny of a collection expression", "Task.WhenAny([{a}, {b}])", "WhenAny"),
        new("WhenAny beside a delay", "Task.WhenAny({a}, {b}, Task.Delay(1))", "WhenAny"),
        new("WhenAny through WaitAsync", "Task.WhenAny({a}.WaitAsync(token), {b})", "WhenAny"),
        new("WhenEach of two", "Task.WhenEach({a}, {b})", "WhenEach", FormValue.AsyncSequence),
        new("WaitAny of two", "Task.WaitAny({a}, {b})", "WaitAny", FormValue.Index),
        new("WhenAny of the collection", "Task.WhenAny({t})", "WhenAny"),
        new("WhenEach of the collection", "Task.WhenEach({t})", "WhenEach", FormValue.AsyncSequence),
        new("WaitAny of the collection", "Task.WaitAny({t})", "WaitAny", FormValue.Index, ArrayOnly: true),
    ];

    public static IReadOnlyList<HeldUse> Uses { get; } =
    [
        new("dropped", "{c};", Loses: true),
        new("awaited", "await {c};", Loses: true),
        new("awaited through ConfigureAwait", "await {c}.ConfigureAwait(false);", Loses: true),
        new("converted to a plain Task", "Func<Task> converted = () => {c};", Loses: true),
        new("waited for", "{c}.Wait();", Loses: true),
        new("its winner awaited", "var winner = await {c};\n        await winner;", Loses: false),
        new("discarded with _ =", "_ = {c};", Loses: false),
        new("held in a local", "var kept = {c};\n        GC.KeepAlive(kept);", Loses: false),
        new("dropped as a sequence", "{c};", Loses: true, FormValue.AsyncSequence),
        new("drained by an await foreach", "await foreach (var each in {c}) { }", Loses: true, FormValue.AsyncSequence),
        new("read by an await foreach", "await foreach (var each in {c}) { GC.KeepAlive(each); }", Loses: false, FormValue.AsyncSequence),
        new("its index dropped", "{c};", Loses: true, FormValue.Index),
        new("its index read", "var index = {c};\n        GC.KeepAlive(index);", Loses: true, FormValue.Index),
    ];

    public static IReadOnlyList<HeldFollowUp> FollowUps { get; } =
    [
        new("nothing after", "", "", ReadsFirst: false, ReadsSecond: false),
        new("each awaited after", "await {a};\n        await {b};", "foreach (var each in {t}) await each;", ReadsFirst: true, ReadsSecond: true),
        new("the first discarded after", "_ = {a};", "_ = {t};", ReadsFirst: true, ReadsSecond: false),
    ];

    /// <summary>
    /// A file with one class per combinator, use and follow-up, holding <paramref name="call"/>'s tasks in
    /// <paramref name="storage"/>, and the Warnings expected, by markup location.
    /// </summary>
    public static (string Source, IReadOnlyList<ExpectedReport> Expected) Use(HeldCall call, HeldStorage storage)
    {
        var expected = new List<ExpectedReport>();
        var classes  = new System.Text.StringBuilder();
        var number   = 0;

        foreach (var combinator in Combinators.Where(combinator => combinator.OfCollection == storage.IsCollection && (!combinator.ArrayOnly || storage.IsArray)))
        foreach (var use in Uses.Where(use => use.Value == combinator.Value))
        foreach (var followUp in FollowUps)
        {
            var lostFirst  = storage.FirstLost && use.Loses && !followUp.ReadsFirst;
            var lostSecond = storage.Second is not null && storage.SecondLost && use.Loses && !followUp.ReadsSecond;

            var expression = combinator.Expression
                                       .Replace("{a}", Marked(storage.First, lostFirst))
                                       .Replace("{t}", Marked(storage.First, lostFirst))
                                       .Replace("{b}", Marked(storage.Second ?? "", lostSecond));
            var after = (storage.IsCollection ? followUp.Collection : followUp.Two)
                       .Replace("{a}", storage.First).Replace("{t}", storage.First).Replace("{b}", storage.Second ?? "");

            var body = $"        {storage.Declare}\n        {use.Statement.Replace("{c}", expression)}\n        {after}";

            body = Mark(body, lostFirst, Report(storage.First), expected);
            body = Mark(body, lostSecond, Report(storage.Second), expected);

            var name = $"Case{number++}";
            classes.Append($"// {storage.Name}, {combinator.Name}, {use.Name}, {followUp.Name}\npublic sealed {(storage.Partial ? "partial " : "")}class {name}\n{{\n    {storage.Members}\n\n")
                   .Append($"    public async Task Run(Service service, bool choose, CancellationToken token, Task<Option<int>> option, ValueTask<Option<int>> optionValue, Task<Result<int, Fault>> result, Task plain, Task<int> count, {call.Type}[] given)\n    {{\n")
                   .Append(body)
                   .Append("\n    }\n}\n\n");

            if (storage.Partial) classes.Append($"public sealed partial class {name}\n{{\n}}\n\n");
        }

        // The combinator's name is read off the body where the reference is marked.
        ExpectedReport Report(string? reference) => new([call.Outcome, reference?.Replace("this.", "") ?? "", ""], Warning: true);

        var source =
            $$"""
              using System;
              using System.Collections.Generic;
              using System.Linq;
              using System.Threading;
              using System.Threading.Tasks;
              using CodoMetis.TypeKit;
              using CodoMetis.TypeKit.Testing;

              public static class Filling
              {
                  public static void Fill<T>(out T first, out T second, T one, T two) { first = one; second = two; }
              }

              {{classes.ToString().Replace("Fill(out", "Filling.Fill(out").Replace("{T}", call.Type).Replace("{call}", call.Call).Replace("{foreign}", call.Foreign)}}
              """;

        return (source, expected);
    }

    private static string Marked(string reference, bool lost) => lost ? $"<[{reference}]>" : reference;

    /// <summary>The first span between <c>&lt;[</c> and <c>]&gt;</c> becomes the next markup location, where <paramref name="lost"/>.</summary>
    private static string Mark(string body, bool lost, ExpectedReport report, List<ExpectedReport> expected)
    {
        if (!lost) return body;

        var name  = report.Arguments[1];
        var open  = body.IndexOf("<[", StringComparison.Ordinal);
        var close = body.IndexOf("]>", open, StringComparison.Ordinal);
        var call  = body.LastIndexOf("Task.", open, StringComparison.Ordinal);
        var method = body[(call + 5)..body.IndexOf('(', call)];

        expected.Add(report with { Arguments = [report.Arguments[0], name, method] });

        return body[..open] + $"{{|#{expected.Count - 1}:" + body[(open + 2)..close] + "|}" + body[(close + 2)..];
    }
}
