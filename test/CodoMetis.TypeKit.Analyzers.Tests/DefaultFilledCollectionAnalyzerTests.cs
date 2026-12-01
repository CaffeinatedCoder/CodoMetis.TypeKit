using CodoMetis.TypeKit.Analyzers.Tests.Variants;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Testing;

namespace CodoMetis.TypeKit.Analyzers.Tests;

/// <summary>CMTK0005: arrays, spans and lists of a no-default struct, created or sized with a length, or cleared.</summary>
public sealed class DefaultFilledCollectionAnalyzerTests
{
    private const string Subjects =
        """
        using System;
        using System.Buffers;
        using System.Collections.Generic;
        using System.Collections.Immutable;
        using System.Runtime.InteropServices;
        using CodoMetis.TypeKit;
        using CodoMetis.TypeKit.ValueObjects;

        public readonly struct Plain : IValue<int>
        {
            public static Plain[] Slots(int n) => new Plain[n];
        }

        public sealed class ValueClass : IValue<int> { }

        [RequireCustomInitialization]
        public struct Guarded { public int N; }

        """;

    private static AnalyzerTest<DefaultFilledCollectionAnalyzer> Test(string code, params DiagnosticResult[] expected)
    {
        var test = new AnalyzerTest<DefaultFilledCollectionAnalyzer>(Subjects + code);
        test.ExpectedDiagnostics.AddRange(expected);
        return test;
    }

    private static DiagnosticResult Cmtk0005(int location, string form, string type) =>
        new DiagnosticResult("CMTK0005", DiagnosticSeverity.Warning).WithLocation(location).WithArguments(form, type);

    private static DiagnosticResult Cleared(int location, string form, string type) =>
        new DiagnosticResult("CMTK0005", DiagnosticSeverity.Warning).WithLocation(location)
            .WithMessage($"{form} sets every slot it clears back to a default '{type}', which passed no factory. Give each slot a value before it is read again, or let go of the collection instead.");

    /// <summary>Both descriptors, the created slots' and the cleared slots', are the one shipped rule.</summary>
    [Fact]
    public void The_descriptor_is_the_published_contract()
    {
        var rules = new DefaultFilledCollectionAnalyzer().SupportedDiagnostics;

        rules.Length.ShouldBe(2);
        rules.ShouldAllBe(rule => rule.Id == "CMTK0005"
                               && rule.Title.ToString() == "Collection filled with default instances"
                               && rule.DefaultSeverity == DiagnosticSeverity.Warning
                               && rule.Category == "Usage"
                               && rule.IsEnabledByDefault);
    }

    [Fact]
    public Task An_array_created_with_a_length_reports() =>
        Test(
            "public static class C { public static Plain[] Slots(int n) => {|#0:new Plain[n]|}; }",
            new DiagnosticResult("CMTK0005", DiagnosticSeverity.Warning)
                .WithLocation(0)
                .WithMessage("An array created with a length fills every slot it creates with a default 'Plain', which passed no factory. Create the elements from values instead, for instance with a collection expression or Select(...).ToArray()."))
            .RunAsync(TestContext.Current.CancellationToken);

    [Fact]
    public Task Every_form_that_creates_default_slots_reports() =>
        Test(
            """
            public static class C
            {
                public static void Run(int n, Plain[] existing)
                {
                    var options = {|#0:new Option<int>[n]|};
                    var results = {|#1:new Result<int, string>[n]|};
                    var guarded = {|#2:new Guarded[n]|};
                    var grid = {|#3:new Plain[n, 2]|};
                    Span<Plain> span = {|#4:stackalloc Plain[n]|};
                    var uninitialized = {|#5:GC.AllocateUninitializedArray<Plain>(n)|};
                    var allocated = {|#6:GC.AllocateArray<Plain>(n)|};
                    {|#7:Array.Resize(ref existing, n)|};
                }

                public static T[] Generic<T>(int n) where T : struct, IValue<int> => {|#8:new T[n]|};
            }
            """,
            Cmtk0005(0, "An array created with a length", "Option<int>"),
            Cmtk0005(1, "An array created with a length", "Result<int, string>"),
            Cmtk0005(2, "An array created with a length", "Guarded"),
            Cmtk0005(3, "An array created with a length", "Plain"),
            Cmtk0005(4, "A stackalloc with a length", "Plain"),
            Cmtk0005(5, "GC.AllocateUninitializedArray", "Plain"),
            Cmtk0005(6, "GC.AllocateArray", "Plain"),
            Cmtk0005(7, "Array.Resize", "Plain"),
            Cmtk0005(8, "An array created with a length", "T"))
            .RunAsync(TestContext.Current.CancellationToken);

    /// <summary>
    /// A constant length or size of zero creates no slot, as <c>new Plain[0]</c> does not: the calls
    /// were reported although the array creation was not.
    /// </summary>
    [Fact]
    public Task A_call_with_a_constant_length_of_zero_stays_silent() =>
        Test(
            """
            public static class C
            {
                public static void Run(Plain[] existing)
                {
                    Array.Resize(ref existing, 0);
                    Array.Resize(ref existing, newSize: 0);
                    var uninitialized = GC.AllocateUninitializedArray<Plain>(0);
                    var allocated = GC.AllocateArray<Plain>(0, pinned: false);
                    const int none = 0;
                    var constant = GC.AllocateArray<Plain>(none);
                }
            }
            """)
            .RunAsync(TestContext.Current.CancellationToken);

    /// <summary>
    /// A multidimensional array holds no element when any dimension is a constant zero, not only when
    /// every one is: <c>new Plain[0, 2]</c> was reported (#227). Across the input class, an array
    /// creation by rank and by which dimension is a constant zero; one with no zero dimension reports.
    /// </summary>
    [Fact]
    public Task An_array_with_any_constant_zero_dimension_stays_silent() =>
        Test(
            """
            public static class C
            {
                public static void Run(int n)
                {
                    const int none = 0;
                    var first = new Plain[0, 2];
                    var second = new Plain[2, 0];
                    var both = new Plain[0, 0];
                    var variable = new Plain[n, 0];
                    var named = new Plain[none, n];
                    var middle = new Plain[2, 0, 2];
                    var last = new Plain[n, 2, 0];
                    var jagged = new Plain[0][];
                    var grid = {|#0:new Plain[2, 2]|};
                    var cube = {|#1:new Plain[n, 1, 2]|};
                }
            }
            """,
            Cmtk0005(0, "An array created with a length", "Plain"),
            Cmtk0005(1, "An array created with a length", "Plain"))
            .RunAsync(TestContext.Current.CancellationToken);

    /// <summary>
    /// The non-generic array factories and the pool create default slots as <c>new Plain[n]</c> does, and
    /// none was reported (#228). Across the input class, an expression that creates an array of a value
    /// object, by the API that creates it: each overload of <c>Array.CreateInstance</c> and
    /// <c>CreateInstanceFromArrayType</c>, <c>Rent</c> on the shared pool, a created one and a derived one.
    /// </summary>
    [Fact]
    public Task The_array_factories_and_the_pool_report() =>
        Test(
            """
            public sealed class Pool : ArrayPool<Plain>
            {
                public override Plain[] Rent(int minimumLength) => [];
                public override void Return(Plain[] array, bool clearArray = false) { }
            }

            public static class C
            {
                public static void Run(int n, int[] lengths, Pool pool)
                {
                    var one = {|#0:Array.CreateInstance(typeof(Plain), n)|};
                    var two = {|#1:Array.CreateInstance(typeof(Plain), 2, 2)|};
                    var three = {|#2:Array.CreateInstance(typeof(Plain), 2, n, 2)|};
                    var four = {|#3:Array.CreateInstance(typeof(Plain), 2, 2, 2, 2)|};
                    var held = {|#4:Array.CreateInstance(typeof(Plain), lengths)|};
                    var bounded = {|#5:Array.CreateInstance(typeof(Plain), new[] { 2 }, new[] { 0 })|};
                    var wide = {|#6:Array.CreateInstance(typeof(Plain), 2L, 2L)|};
                    var fromArray = {|#7:Array.CreateInstanceFromArrayType(typeof(Plain[]), n)|};
                    var fromGrid = {|#8:Array.CreateInstanceFromArrayType(typeof(Plain[,]), 2, 2)|};
                    var fromBounded = {|#9:Array.CreateInstanceFromArrayType(typeof(Plain[]), [2], [1])|};
                    var shared = {|#10:ArrayPool<Plain>.Shared.Rent(n)|};
                    var created = {|#11:ArrayPool<Plain>.Create().Rent(3)|};
                    var derived = {|#12:pool.Rent(3)|};
                    var options = {|#13:Array.CreateInstance(typeof(Option<int>), n)|};
                }

                public static Array Generic<T>(int n) where T : struct, IValue<int> => {|#14:Array.CreateInstance(typeof(T), n)|};
            }
            """,
            Cmtk0005(0, "Array.CreateInstance", "Plain"),
            Cmtk0005(1, "Array.CreateInstance", "Plain"),
            Cmtk0005(2, "Array.CreateInstance", "Plain"),
            Cmtk0005(3, "Array.CreateInstance", "Plain"),
            Cmtk0005(4, "Array.CreateInstance", "Plain"),
            Cmtk0005(5, "Array.CreateInstance", "Plain"),
            Cmtk0005(6, "Array.CreateInstance", "Plain"),
            Cmtk0005(7, "Array.CreateInstanceFromArrayType", "Plain"),
            Cmtk0005(8, "Array.CreateInstanceFromArrayType", "Plain"),
            Cmtk0005(9, "Array.CreateInstanceFromArrayType", "Plain"),
            Cmtk0005(10, "ArrayPool.Rent", "Plain"),
            Cmtk0005(11, "ArrayPool.Rent", "Plain"),
            Cmtk0005(12, "ArrayPool.Rent", "Plain"),
            Cmtk0005(13, "Array.CreateInstance", "Option<int>"),
            Cmtk0005(14, "Array.CreateInstance", "T"))
            .RunAsync(TestContext.Current.CancellationToken);

    /// <summary>
    /// A constant zero length in any dimension creates no slot, and a <c>Type</c> the rule cannot read names
    /// no element: a variable, <c>GetType()</c>, a nullable value object, an array of another type.
    /// </summary>
    [Fact]
    public Task The_array_factories_with_a_zero_length_or_an_unknown_type_stay_silent() =>
        Test(
            """
            public static class C
            {
                public static void Run(int n, Type type, Plain a)
                {
                    var one = Array.CreateInstance(typeof(Plain), 0);
                    var first = Array.CreateInstance(typeof(Plain), 0, n);
                    var second = Array.CreateInstance(typeof(Plain), n, 0);
                    var third = Array.CreateInstance(typeof(Plain), n, 2, 0);
                    var listed = Array.CreateInstance(typeof(Plain), 2, 0, 2, 2);
                    var bounded = Array.CreateInstance(typeof(Plain), new[] { 0 }, new[] { 5 });
                    var wide = Array.CreateInstance(typeof(Plain), 2L, 0L);
                    var fromArray = Array.CreateInstanceFromArrayType(typeof(Plain[]), 0);
                    var fromGrid = Array.CreateInstanceFromArrayType(typeof(Plain[,]), n, 0);
                    var shared = ArrayPool<Plain>.Shared.Rent(0);
                    var created = ArrayPool<Plain>.Create().Rent(minimumLength: 0);

                    var variable = Array.CreateInstance(type, n);
                    var runtime = Array.CreateInstance(a.GetType(), n);
                    var nullable = Array.CreateInstance(typeof(Plain?), n);
                    var numbers = Array.CreateInstance(typeof(int), n);
                    var jagged = Array.CreateInstance(typeof(Plain[]), n);
                    var other = Array.CreateInstanceFromArrayType(typeof(int[]), n);
                    var unknown = Array.CreateInstanceFromArrayType(type, n);
                    var pooled = ArrayPool<int>.Shared.Rent(n);
                    var instance = Activator.CreateInstance(typeof(Plain));
                }
            }
            """)
            .RunAsync(TestContext.Current.CancellationToken);

    /// <summary>
    /// <c>CollectionsMarshal.SetCount</c> makes room in a list without putting an item there, as
    /// <c>Array.Resize</c> does in an array, and was not reported (#229). Across the input class, a list's
    /// count set by that call: by element type, with the type argument inferred or written, the count named,
    /// through a type parameter, and on a list a derived class holds.
    /// </summary>
    [Fact]
    public Task Setting_a_list_s_count_reports() =>
        Test(
            """
            public sealed class Ids : List<Plain> { }

            public static class C
            {
                public static void Run(int n, List<Plain> plain, List<Option<int>> options, List<Result<int, string>> results, List<Guarded> guarded, Ids ids)
                {
                    {|#0:CollectionsMarshal.SetCount(plain, n)|};
                    {|#1:CollectionsMarshal.SetCount<Plain>(plain, 3)|};
                    {|#2:CollectionsMarshal.SetCount(count: n, list: plain)|};
                    {|#3:CollectionsMarshal.SetCount(options, n)|};
                    {|#4:CollectionsMarshal.SetCount(results, n)|};
                    {|#5:CollectionsMarshal.SetCount(guarded, n)|};
                    {|#6:CollectionsMarshal.SetCount(ids, n)|};
                }

                public static void Generic<T>(List<T> list, int n) where T : struct, IValue<int> => {|#7:CollectionsMarshal.SetCount(list, n)|};
            }
            """,
            Cmtk0005(0, "CollectionsMarshal.SetCount", "Plain"),
            Cmtk0005(1, "CollectionsMarshal.SetCount", "Plain"),
            Cmtk0005(2, "CollectionsMarshal.SetCount", "Plain"),
            Cmtk0005(3, "CollectionsMarshal.SetCount", "Option<int>"),
            Cmtk0005(4, "CollectionsMarshal.SetCount", "Result<int, string>"),
            Cmtk0005(5, "CollectionsMarshal.SetCount", "Guarded"),
            Cmtk0005(6, "CollectionsMarshal.SetCount", "Plain"),
            Cmtk0005(7, "CollectionsMarshal.SetCount", "T"))
            .RunAsync(TestContext.Current.CancellationToken);

    /// <summary>
    /// A count of zero empties the list and adds no slot, as <c>new Plain[0]</c> creates none, however the
    /// zero is written; a list of another element type, a nullable value object's included, has no slot to judge.
    /// </summary>
    [Fact]
    public Task Setting_a_list_s_count_to_zero_or_of_another_type_stays_silent() =>
        Test(
            """
            public static class C
            {
                public static void Run(int n, List<Plain> plain, List<int> numbers, List<Plain?> nullable, List<ValueClass> classes)
                {
                    const int none = 0;
                    CollectionsMarshal.SetCount(plain, 0);
                    CollectionsMarshal.SetCount(plain, count: 0);
                    CollectionsMarshal.SetCount(count: none, list: plain);
                    CollectionsMarshal.SetCount(plain, (byte)0);
                    CollectionsMarshal.SetCount(plain, '\0');
                    CollectionsMarshal.SetCount(numbers, n);
                    CollectionsMarshal.SetCount(nullable, n);
                    CollectionsMarshal.SetCount(classes, n);
                    plain.Capacity = n;
                    var sized = new List<Plain>(n);
                }
            }
            """)
            .RunAsync(TestContext.Current.CancellationToken);

    /// <summary>
    /// A write to <c>ImmutableArray&lt;T&gt;.Builder.Count</c> grows the builder with <c>default</c> items, as
    /// <c>CollectionsMarshal.SetCount</c> does a list, and was not reported (#269). Across the input class, a
    /// builder's count written: by element type, by what writes it (an assignment, <c>+=</c>, <c>*=</c>,
    /// <c>++</c> before and after, a deconstruction, an initializer's member, a null-conditional assignment),
    /// through a type parameter and parentheses, in a lambda and a local function, and with the count a
    /// constant that is not zero.
    /// </summary>
    [Fact]
    public Task Setting_a_builder_s_count_reports() =>
        Test(
            """
            public sealed class Holder { public ImmutableArray<Plain>.Builder Items { get; } = ImmutableArray.CreateBuilder<Plain>(); }

            public static class C
            {
                public static void Run(int n, ImmutableArray<Plain>.Builder plain, ImmutableArray<Option<int>>.Builder options, ImmutableArray<Result<int, string>>.Builder results, ImmutableArray<Guarded>.Builder guarded)
                {
                    {|#0:plain.Count = n|};
                    {|#1:plain.Count = 3|};
                    {|#2:plain.Count += n|};
                    {|#3:plain.Count *= 2|};
                    {|#4:plain.Count++|};
                    {|#5:++plain.Count|};
                    {|#6:(plain.Count, var other) = (n, n)|};
                    {|#7:(plain).Count = n|};
                    {|#8:options.Count = n|};
                    {|#9:results.Count = n|};
                    {|#10:guarded.Count = n|};
                    {|#11:ImmutableArray.CreateBuilder<Plain>().Count = n|};
                    var holder = new Holder { Items = { {|#12:Count = n|} } };
                    Action later = () => {|#13:plain.Count = n|};
                    void Local() => {|#14:plain.Count = n|};
                }

                public static void Generic<T>(ImmutableArray<T>.Builder builder, int n) where T : struct, IValue<int> => {|#15:builder.Count = n|};

                public static void Maybe(ImmutableArray<Plain>.Builder? builder, int n)
                {
                    builder?{|#16:.Count = n|};
                    builder?{|#17:.Count += n|};
                }
            }
            """,
            Cmtk0005(0, "A write to ImmutableArray.Builder.Count", "Plain"),
            Cmtk0005(1, "A write to ImmutableArray.Builder.Count", "Plain"),
            Cmtk0005(2, "A write to ImmutableArray.Builder.Count", "Plain"),
            Cmtk0005(3, "A write to ImmutableArray.Builder.Count", "Plain"),
            Cmtk0005(4, "A write to ImmutableArray.Builder.Count", "Plain"),
            Cmtk0005(5, "A write to ImmutableArray.Builder.Count", "Plain"),
            Cmtk0005(6, "A write to ImmutableArray.Builder.Count", "Plain"),
            Cmtk0005(7, "A write to ImmutableArray.Builder.Count", "Plain"),
            Cmtk0005(8, "A write to ImmutableArray.Builder.Count", "Option<int>"),
            Cmtk0005(9, "A write to ImmutableArray.Builder.Count", "Result<int, string>"),
            Cmtk0005(10, "A write to ImmutableArray.Builder.Count", "Guarded"),
            Cmtk0005(11, "A write to ImmutableArray.Builder.Count", "Plain"),
            Cmtk0005(12, "A write to ImmutableArray.Builder.Count", "Plain"),
            Cmtk0005(13, "A write to ImmutableArray.Builder.Count", "Plain"),
            Cmtk0005(14, "A write to ImmutableArray.Builder.Count", "Plain"),
            Cmtk0005(15, "A write to ImmutableArray.Builder.Count", "T"),
            Cmtk0005(16, "A write to ImmutableArray.Builder.Count", "Plain"),
            Cmtk0005(17, "A write to ImmutableArray.Builder.Count", "Plain"))
            .RunAsync(TestContext.Current.CancellationToken);

    /// <summary>
    /// A count of zero empties the builder, however the zero is written; <c>--</c> and <c>-=</c> take slots
    /// away; a read writes nothing; and a builder of another element type, a nullable value object's
    /// included, has no slot to judge. The other settable members and the other builders add no item.
    /// </summary>
    [Fact]
    public Task Setting_a_builder_s_count_to_zero_shrinking_it_or_of_another_type_stays_silent() =>
        Test(
            """
            public static class C
            {
                public static int Run(int n, ImmutableArray<Plain>.Builder plain, ImmutableArray<int>.Builder numbers, ImmutableArray<Plain?>.Builder nullable, ImmutableArray<ValueClass>.Builder classes, ImmutableList<Plain>.Builder list)
                {
                    const int none = 0;
                    plain.Count = 0;
                    plain.Count = none;
                    plain.Count = (byte)0;
                    plain.Count = '\0';
                    plain.Count += 0;
                    plain.Count--;
                    --plain.Count;
                    plain.Count -= n;
                    numbers.Count = n;
                    nullable.Count = n;
                    classes.Count = n;
                    plain.Capacity = n;
                    var sized = ImmutableArray.CreateBuilder<Plain>(n);
                    var read = plain.Count + list.Count;
                    var name = nameof(plain.Count);
                    n = plain.Count;
                    return read;
                }
            }
            """)
            .RunAsync(TestContext.Current.CancellationToken);

    /// <summary>
    /// <c>Array.Clear</c> and <c>Span&lt;T&gt;.Clear()</c> set each slot back to <c>default</c> without the
    /// word, so CMTK0001 saw nothing, and create none, so this rule saw nothing either (#270). Across the
    /// input class, a collection cleared: both overloads of <c>Array.Clear</c> with their arguments in order
    /// and named, an array of each rank, a span from an array, a list and memory, by element type, through
    /// a type parameter, in a lambda and a local function, and behind a null-conditional access.
    /// </summary>
    [Fact]
    public Task Clearing_an_array_or_a_span_reports() =>
        Test(
            """
            public static class C
            {
                public static void Run(int n, Plain[] plain, Plain[,] grid, Option<int>[] options, Result<int, string>[] results, Guarded[] guarded, List<Plain> list, Span<Plain> span, Memory<Plain> memory)
                {
                    {|#0:Array.Clear(plain)|};
                    {|#1:Array.Clear(plain, 0, n)|};
                    {|#2:Array.Clear(length: n, index: 0, array: plain)|};
                    {|#3:Array.Clear(plain, 0, plain.Length)|};
                    {|#4:Array.Clear(grid)|};
                    {|#5:Array.Clear((Array)plain)|};
                    {|#6:Array.Clear(options)|};
                    {|#7:Array.Clear(results)|};
                    {|#8:Array.Clear(guarded)|};
                    {|#9:plain.AsSpan().Clear()|};
                    {|#10:span.Clear()|};
                    {|#11:span[..n].Clear()|};
                    {|#12:memory.Span.Clear()|};
                    {|#13:CollectionsMarshal.AsSpan(list).Clear()|};
                    {|#14:options.AsSpan().Clear()|};
                    {|#15:new Span<Guarded>(guarded).Clear()|};
                    Action later = () => {|#18:Array.Clear(plain)|};
                    void Local() => {|#19:plain.AsSpan().Clear()|};
                }

                public static void Maybe(Plain[]? plain)
                {
                    plain?{|#20:.AsSpan().Clear()|};
                    {|#21:Array.Clear(plain!)|};
                }

                public static void Generic<T>(T[] array, Span<T> span) where T : struct, IValue<int>
                {
                    {|#16:Array.Clear(array)|};
                    {|#17:span.Clear()|};
                }
            }
            """,
            Cleared(0, "Array.Clear", "Plain"),
            Cleared(1, "Array.Clear", "Plain"),
            Cleared(2, "Array.Clear", "Plain"),
            Cleared(3, "Array.Clear", "Plain"),
            Cleared(4, "Array.Clear", "Plain"),
            Cleared(5, "Array.Clear", "Plain"),
            Cleared(6, "Array.Clear", "Option<int>"),
            Cleared(7, "Array.Clear", "Result<int, string>"),
            Cleared(8, "Array.Clear", "Guarded"),
            Cleared(9, "Span.Clear", "Plain"),
            Cleared(10, "Span.Clear", "Plain"),
            Cleared(11, "Span.Clear", "Plain"),
            Cleared(12, "Span.Clear", "Plain"),
            Cleared(13, "Span.Clear", "Plain"),
            Cleared(14, "Span.Clear", "Option<int>"),
            Cleared(15, "Span.Clear", "Guarded"),
            Cleared(16, "Array.Clear", "T"),
            Cleared(17, "Span.Clear", "T"),
            Cleared(18, "Array.Clear", "Plain"),
            Cleared(19, "Span.Clear", "Plain"),
            Cleared(20, "Span.Clear", "Plain"),
            Cleared(21, "Array.Clear", "Plain"))
            .RunAsync(TestContext.Current.CancellationToken);

    /// <summary>
    /// A constant length of zero clears nothing, however it is written, while an index of zero says nothing
    /// about the length. An array held as <c>Array</c> could be anything, a jagged array's slots are arrays,
    /// and a collection of another element type has no slot to judge. The clears that take items away
    /// leave no default behind, and returning a rented array cleared hands it back.
    /// </summary>
    [Fact]
    public Task Clearing_nothing_another_type_or_a_collection_that_shrinks_stays_silent() =>
        Test(
            """
            public static class C
            {
                public static void Run(int n, Plain[] plain, Plain[][] jagged, Array untyped, int[] numbers, Plain?[] nullable, ValueClass[] classes, List<Plain> list, ImmutableArray<Plain>.Builder builder)
                {
                    const int none = 0;
                    Array.Clear(plain, 0, 0);
                    Array.Clear(plain, n, 0);
                    Array.Clear(plain, n, none);
                    Array.Clear(length: 0, index: n, array: plain);
                    Array.Clear(plain, n, (byte)0);
                    Array.Clear(untyped);
                    Array.Clear(untyped, 0, n);
                    Array.Clear(jagged);
                    Array.Clear(numbers);
                    Array.Clear(nullable);
                    Array.Clear(classes);
                    numbers.AsSpan().Clear();
                    nullable.AsSpan().Clear();
                    classes.AsSpan().Clear();
                    jagged.AsSpan().Clear();
                    list.Clear();
                    builder.Clear();
                    new HashSet<Plain>().Clear();
                    ArrayPool<Plain>.Shared.Return(plain, clearArray: true);
                }
            }
            """)
            .RunAsync(TestContext.Current.CancellationToken);

    /// <summary>
    /// <c>ArrayPool&lt;T&gt;.Rent</c>, <c>CollectionsMarshal.SetCount</c>, a builder's <c>Count</c>, the two clears and the
    /// <c>typeof</c> factories judge their element as
    /// <c>GC.AllocateArray&lt;T&gt;</c> does, across every kind of <see cref="TypeArgumentKinds"/>: each
    /// reports exactly where the generic allocator does. <c>typeof</c> takes neither <c>dynamic</c> (CS1962) nor a nullable reference type
    /// (CS8639), so those two kinds run the others alone.
    /// </summary>
    [Theory]
    [MemberData(nameof(Kinds))]
    public async Task The_factories_judge_each_kind_as_the_generic_allocator_does(string kindName)
    {
        var kind    = TypeArgumentKinds.All.Single(candidate => candidate.Name == kindName);
        var typeOf  = kind.Argument is not ("dynamic" or "string?");
        var source  =
            $$"""
              #nullable enable
              using System.Buffers;
              using System.Collections.Immutable;
              using System.Runtime.InteropServices;

              public static class Use{{kind.Parameters}} {{kind.Where}}
              {
                  public static void M(int n)
                  {
                      _ = GC.AllocateArray<{{kind.Argument}}>(n);
                      _ = ArrayPool<{{kind.Argument}}>.Shared.Rent(n);
                      CollectionsMarshal.SetCount(new List<{{kind.Argument}}>(), n);
                      ImmutableArray.CreateBuilder<{{kind.Argument}}>().Count = n;
                      Array.Clear(Array.Empty<{{kind.Argument}}>());
                      Array.Clear(Array.Empty<{{kind.Argument}}>(), 0, n);
                      Span<{{kind.Argument}}>.Empty.Clear();
                      {{(typeOf ? $"_ = Array.CreateInstance(typeof({kind.Argument}), n);" : "")}}
                      {{(typeOf ? $"_ = Array.CreateInstance(typeof({kind.Argument}), n, n);" : "")}}
                      {{(typeOf ? $"_ = Array.CreateInstanceFromArrayType(typeof({kind.Argument}[]), n);" : "")}}
                  }
              }
              """;

        var forms = await ReportedForms(source, kind.Net11);

        var reported = forms.Contains("GC.AllocateArray");
        if (kind is KindOfType { Is: var type } && type.HasFlag(Is.Struct) && type.HasFlag(Is.ValueObjectMarker)) reported.ShouldBeTrue("a value object struct is the positive control");

        string[] always    = ["ArrayPool.Rent", "CollectionsMarshal.SetCount", "A write to ImmutableArray.Builder.Count", "Array.Clear", "Array.Clear", "Span.Clear"];
        string[] factories = typeOf
            ? [.. always, "Array.CreateInstance", "Array.CreateInstance", "Array.CreateInstanceFromArrayType"]
            : always;
        forms.Where(form => form != "GC.AllocateArray").Order().ShouldBe(reported ? factories.Order() : []);
    }

    public static TheoryData<string> Kinds() => [.. TypeArgumentKinds.All.Where(kind => kind.Mentions.All(Declared)).Select(kind => kind.Name)];

    private static bool Declared(string attribute) => RealTypeKit.Assembly.GetType($"CodoMetis.TypeKit.{attribute}Attribute") is not null;

    /// <summary>The form of each CMTK0005 the analyzer reports in <paramref name="source"/>, which must compile.</summary>
    private static async Task<string[]> ReportedForms(string source, bool net11 = false)
    {
        var cancellation = TestContext.Current.CancellationToken;
        var references   = await (net11 ? Net11.ReferenceAssemblies : ReferenceAssemblies.Net.Net100).ResolveAsync(LanguageNames.CSharp, cancellation);
        var compilation  = CSharpCompilation.Create(
            "Kinds",
            [
                CSharpSyntaxTree.ParseText(source, cancellationToken: cancellation),
                CSharpSyntaxTree.ParseText(TypeArgumentKinds.Candidates, cancellationToken: cancellation),
                .. net11 ? [CSharpSyntaxTree.ParseText(TypeArgumentKinds.Candidates11, cancellationToken: cancellation)] : Array.Empty<SyntaxTree>(),
            ],
            [.. references, RealTypeKit.Reference],
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        compilation.GetDiagnostics(cancellation).Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).ShouldBeEmpty();

        var diagnostics = await compilation.WithAnalyzers([new DefaultFilledCollectionAnalyzer()]).GetAnalyzerDiagnosticsAsync(cancellation);
        return [.. diagnostics.Select(diagnostic => diagnostic.GetMessage().Split([" fills ", " sets "], StringSplitOptions.None)[0])];
    }

    /// <summary>
    /// A zero of any integral type creates no slot: a dimension may be a <c>long</c>, <c>uint</c> or
    /// <c>ulong</c>, and a <c>stackalloc</c> size's constant is read before its conversion to <c>int</c>,
    /// so <c>0L</c> and <c>(byte)0</c> were reported where <c>0</c> was not.
    /// </summary>
    [Fact]
    public Task A_zero_of_any_integral_type_stays_silent() =>
        Test(
            """
            public static class C
            {
                public static void Run(int n, Plain[] existing)
                {
                    var asLong = new Plain[0L];
                    var asUnsigned = new Plain[0u, 2];
                    var asUnsignedLong = new Plain[2, 0ul];
                    var asByte = new Plain[(byte)0];
                    var asChar = new Plain['\0'];
                    Span<Plain> stackByte = stackalloc Plain[(byte)0];
                    Span<Plain> stackShort = stackalloc Plain[(short)0];
                    Span<Plain> stackChar = stackalloc Plain['\0'];
                    var allocated = GC.AllocateArray<Plain>((byte)0);
                    Array.Resize(ref existing, '\0');
                    var one = {|#0:new Plain[1L]|};
                    Span<Plain> stackOne = {|#1:stackalloc Plain[(byte)1]|};
                }
            }
            """,
            Cmtk0005(0, "An array created with a length", "Plain"),
            Cmtk0005(1, "A stackalloc with a length", "Plain"))
            .RunAsync(TestContext.Current.CancellationToken);

    /// <summary>
    /// The subjects' own <c>new Plain[1]</c> inside <c>Plain</c> doubles as the exemption for the type
    /// itself. Nothing here starts with a default element of a no-default struct.
    /// </summary>
    [Fact]
    public Task Arrays_with_values_empty_ones_and_other_element_types_stay_silent() =>
        Test(
            """
            public static class C
            {
                public static void Run(int n, Plain a, Plain b)
                {
                    var empty = new Plain[0];
                    var filled = new Plain[] { a, b };
                    var sized = new Plain[2] { a, b };
                    Plain[] expression = [a, b];
                    var numbers = new int[n];
                    var nullable = new Plain?[n];
                    var classes = new ValueClass[n];
                    var jagged = new Plain[n][];
                    Span<Plain> initialized = stackalloc Plain[] { a, b };
                    var none = GC.AllocateArray<int>(n);
                }
            }
            """)
            .RunAsync(TestContext.Current.CancellationToken);

    [Fact]
    public Task A_compilation_without_TypeKit_is_left_alone() =>
        new AnalyzerTest<DefaultFilledCollectionAnalyzer>("public static class S { public static int[] F(int n) => new int[n]; }", referenceTypeKit: false)
            .RunAsync(TestContext.Current.CancellationToken);
}
