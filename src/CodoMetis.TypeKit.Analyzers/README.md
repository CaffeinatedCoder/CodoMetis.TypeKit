# CodoMetis.TypeKit.Analyzers

The build-time checks for [CodoMetis.TypeKit](https://www.nuget.org/packages/CodoMetis.TypeKit).
They catch code that compiles but does less than it appears to: an instance that passed no factory,
a result nobody read, or a value object that was never generated.

What it does for you:

- **No empty values.** A `default` value object, `Option` or `Result` fails the build, whether you
  wrote it or a call like `FirstOrDefault` handed it out.
- **No ignored outcomes.** A `Result` or `Option` you drop fails the build, unless you say so with
  `_`.
- **No skipped validation.** Rebuilding a value object without its rules fails the build, and so
  does a value object that nothing generates.
- **Constraints C# can't express.** `[Abstract]`, `[Sealed]`, `[Distinct]` and the other attributes
  on a type parameter are checked at every use of the generic.
- **Closed sets that stay correct.** A `Match` bound by position, or a member reassigned outside its
  declaration, fails the build.
- **Razor too.** Every rule runs in `.razor` and `.cshtml` files.

You don't reference this package yourself. `CodoMetis.TypeKit` depends on it, so every project that
can see `Option`, `Result` or the value-object interfaces gets the rules, directly or through another
project. The two packages share a version and move together.

## Rules

| Id | Severity | Reports |
|---|---|---|
| CMTK0001 | Error | `default`, `default(T)`, `new T()`, `new()` and `new T { }` of a value object, an `Option`, a `Result`, or a struct marked `[RequireCustomInitialization]`. Also through a type parameter whose constraints make it one of those. Not reported: a default that is only compared (`id == default`, `id.Equals(default)`, `ThrowIfEqual(id, default)`, `Assert.NotEqual(default, id)`), which is a guard, and one assigned to an `out` parameter of a Try method that returns `bool`. |
| CMTK0002 | Error | A type implements `IValue<T>`, `IValidatedValue<,,>` or `IClosedSet<TSelf>`, but the compilation doesn't reference `CodoMetis.TypeKit.Generators`. So nothing is generated for it: no field, no `Value`, no factory, or for a closed set no name and no `Match`. |
| CMTK0003 | Error | A `Result` or `Option` that a call returns, or a collection or a tuple of them that the statement made, dropped. It counts as dropped as a statement, awaited or not; when its `Task` is converted to a plain `Task`, also where a method group is the conversion; through `Wait`; in a loop that never reads it; and in a branch of a conditional, a `switch` expression or a `??` that picked the call. Also an assertion of `CodoMetis.TypeKit.Testing` on a task, left without `await`. `_` says you mean the drop. Tasks you hold that nothing reads but a `Task.WhenAny`, `Task.WhenEach` or `Task.WaitAny` whose answer you drop are a Warning. |
| CMTK0004 | Error | `Materialize`, which rebuilds a value object without its rules, called or referenced anywhere but the EF Core package. |
| CMTK0005 | Warning | An array, span or list of a value object, `Option`, `Result` or `[RequireCustomInitialization]` struct given a length, so every slot starts as `default`. A constant length of zero, in any dimension, isn't reported. Also an array or span of one cleared with `Array.Clear` or `Span<T>.Clear()`, so every slot goes back to `default`. |
| CMTK0006 | Warning | A field or auto-property of such a type, in a class, that no initializer, `required` or constructor sets. Also a `required` one that a `[SetsRequiredMembers]` constructor doesn't set. |
| CMTK0007 | Info | `FromKnownGood` given a value that comes straight from a parameter. |
| CMTK0008 | Warning | The values inside two different value objects compared, `order.CustomerId.Value == product.Id.Value`, or the two value objects themselves compared through `Equals(object)`. |
| CMTK0009 | Warning | A call that returns the `default` of such a type when it finds nothing: `FirstOrDefault()`, `GetValueOrDefault()`, `Option<T>.OrDefault()` and their kind, and the side of a `LeftJoin`, `RightJoin` or `FullJoin` with no match. Also `FirstOrNone`, `SingleOrNone` or `FirstOrError` on a query given a delegate, which reads every row. |
| CMTK0010 | Error | A type argument that breaks a constraint its parameter declares by attribute: `[Abstract]`, `[Sealed]`, `[Record]`, `[Concrete]`, `[Interface]`, `[Unsealed]`, `[ValueObject]`, `[ClosedSet]`, `[FlagsEnum]`, `[ReadOnlyStruct]`, `[UnionType]` or `[ClosedHierarchy]`. Also a pair of arguments for two parameters marked `[Distinct]` or `[Unrelated]` that are one type, or related by inheritance, implementation or boxing, reported once at the later argument. Checked at any closed use, written or inferred: a base type, a member, a parameter, a local, a `typeof`, an attribute, a call or a method group, a member of a generic extension block, whose arguments the receiver gives, and a method the compiler calls for a `foreach`, an `await`, a deconstruction, a positional pattern or a collection expression (there, `[Abstract]`, `[Sealed]`, `[Record]` and `[Concrete]` join in 3.0.0). A type parameter passed on without the attribute is a breach too. A method that implements an interface's method, or overrides one, carries the constraint of what it implements, a static one and one a base class declares included. |
| CMTK0011 | Error | A concrete class that derives from or implements a type marked `[RequireParameterlessConstructor]`, directly or through another, without a parameterless constructor of the accessibility it asks for. A struct is never reported: its parameterless constructor is public and can be nothing else. The code fix writes or changes the constructor. |
| CMTK0012 | Error | A closed set's `Match` given an argument by position. It binds to whichever member is declared at that place, so reordering the members swaps the branches. The code fix names every argument. |
| CMTK0013 | Error | A closed set's member written outside its declaration: in the static constructor, after the generators named the instance it held, or in another static field's initializer, before. |
| CMTK0014 | Warning | A `FaultKind` or a `ConstructorAccessibility` that names no member: a cast, `default(FaultKind)`, `new FaultKind()`, a zero, or a folded constant such as `~FaultKind.NotFound`. A value that is only compared (`kind == default`, a pattern, a `case`) is a guard and isn't reported. |
| CMTK0015 | Warning | `[MemberName]` on a field of a type that isn't a closed set, such as an enum's member. The attribute names a closed set's member, and nothing reads it anywhere else. |

The ids are public contract and never change meaning. The generators' own build errors, CMTK1000 to
CMTK1024, of which CMTK1023 is a warning, come from `CodoMetis.TypeKit.Generators`, and its README
lists them.

Every rule also runs in `.razor` and `.cshtml` files (see [Generated code](#generated-code-and-razor)).

One code fix answers the compiler instead of a rule: [Add Create](#add-create) writes the `Create` a
validated value object is missing.

## CMTK0001

A `default` value object wraps `default(T)` and passed no rule. A `default` result is neither a
success nor an error, and every member that picks a branch throws on it.

```csharp
OrderId id = default;                       // CMTK0001: create it with OrderId.From
var code = new ProductCode();               // CMTK0001: create it with Create, TryFrom or FromKnownGood
Result<Order, OrderFault> pending = new();  // CMTK0001: use Result.Success(value) or Result.Error(error)

T Empty<T>() where T : struct, IValue<Guid> => default;   // CMTK0001, through the constraint
```

Create it through a factory instead:

```csharp
OrderId id = OrderId.New();
var code = ProductCode.FromKnownGood("ABC");
Result<Order, OrderFault> pending = Result.Error(OrderFault.Empty);
```

**A default that is only compared is fine.** It guards against exactly those defaults, or asserts that
one isn't there:

```csharp
if (id == default) throw new ArgumentException("An order id is required.", nameof(id));
if (option != default) { /* … */ }
if (id.Equals(default(OrderId)) || EqualityComparer<OrderId>.Default.Equals(id, default)) { /* … */ }
ArgumentOutOfRangeException.ThrowIfEqual(id, default);
Assert.NotEqual(default, id);
id.ShouldNotBe(default);
```

That means an operand of `==` or `!=`, or an argument of a call whose name says it compares: one of
its words is `Equal`, `Equals` or `Compare`, or its last word is `Be`. That covers `Equals`,
`ReferenceEquals`, `ThrowIfEqual`, `ThrowIfNotEqual`, `CompareTo`, a comparer's `Compare`, and the
assertions `Equal` and `NotEqual` (xUnit), `AreEqual` and `AreNotEqual` (MSTest), `EqualTo` (NUnit),
and `ShouldBe` and `ShouldNotBe` (Shouldly). The `default` has to be the argument itself. Anything
else still reports: `Assert.Contains(default, ids)`, `WithEquality(default)`,
`Assert.Equal(Wrap(default), id)`, and the second `default` of `id == default ? default : id`.

**The Try pattern is fine.** A `default` assigned to an `out` parameter of a method that returns
`bool` is how `int.TryParse` writes it. The caller reads the parameter only when the method returned
`true`:

```csharp
public bool TryFind(string key, out OrderId id)
{
    if (_ids.TryGetValue(key, out var found)) { id = found; return true; }

    id = default;
    return false;
}
```

The rule doesn't follow which value the method returns. It leaves alone `default` and `default(T)`
assigned whole, or through a conditional or a switch arm (`id = found ? OrderId.From(g) : default;`),
to an `out` parameter of a method, local function or lambda that returns `bool`. These still report:
an `out` parameter of a method that returns anything else, a `ref` parameter, `new()`, and a default
kept in a local or a field first.

**Mark your own struct** when its `default` isn't a valid instance:

```csharp
[RequireCustomInitialization("Use Money.Of(amount, currency)")]
public readonly record struct Money { /* … */ }
```

The rule reports the message you give, as `Option` and `Result` name their own factories.

A struct made of value objects, such as
`readonly record struct OrderLine(OrderId Order, Quantity Quantity)`, isn't one itself. Its `default`
holds default value objects that no rule sees, because the rules don't look inside another struct.
Mark it with `[RequireCustomInitialization]`, and CMTK0001, CMTK0005, CMTK0006 and CMTK0009 then treat
it as they treat a value object.

**Good to know**

- **Code inside the type itself is exempt**, since its factories have to construct it.
- **A `Nullable<T>` of a value object isn't reported.** It is a null, not an instance.
- **Some defaults are out of the rule's sight.** An array created with a length, or an unassigned
  field of a class, can still hold a `default`. So an uninitialized `Result` throws, rather than
  report an error it never had.

## CMTK0002

A value object in a project without the generators would compile with nothing in it. This rule turns
that into an error.

The generators are built on [Metalama](https://postsharp.net/metalama), which generates C# code at
compile time from templates written in C#. They apply through a transitive project fabric, not an attribute on the interfaces, which
keeps the base package free of Metalama. The price is that a project that sees the interfaces but
not the generators compiles a value object with nothing in it, silently. A closed set fails to
compile there anyway, on the interface members nobody implemented, and the rule says why.

```csharp
public readonly partial record struct OrderId : IValue<Guid>;   // CMTK0002 without CodoMetis.TypeKit.Generators
```

Reference `CodoMetis.TypeKit.Generators` in the project that declares value objects. Projects that
only reference that one inherit it.

## CMTK0003

A dropped `Result` is an error nobody sees, and a dropped `Option` an absence nobody handles.

```csharp
Email.Create(input);                         // CMTK0003: validated, and the verdict forgotten
await orders.CancelAsync(id);                // CMTK0003: it may have failed
_ = cache.Remove(key);                       // an explicit discard is silent
```

**Tasks.** A `Task<Result<...>>` converts implicitly to `Task`, which drops the result just as
silently. That is reported too:

```csharp
Task Cancel(Guid id) => orders.CancelAsync(id);           // CMTK0003: the Result is gone
Func<Task> cancel = () => orders.CancelAsync(id);         // CMTK0003
async Task CancelQuietly(Guid id) => _ = await orders.CancelAsync(id);   // an explicit discard is silent
```

The conversion of a call's task is reported in a `return`, an expression body, a lambda or an
argument (`Task.WhenAny(orders.CancelAsync(id), timeout)`). So is a method group converted to a
delegate that returns `Task`, which drops the result on every call:

```csharp
Func<Guid, Task> cancel = orders.CancelAsync;             // CMTK0003
bus.Subscribe<Guid>(orders.CancelAsync);                  // CMTK0003: the parameter is a Func<T, Task>
```

A task you still hold isn't dropped, whether you await it as it is or through `ConfigureAwait` or
`WaitAsync`. Those hand on the task they are called on, so through them a call's task is still that
call's: `await orders.CancelAsync(id).ConfigureAwait(false);` is reported, naming `CancelAsync`. An
explicit cast, to `Task` or to the delegate type, says you mean the drop. A `ValueTask<T>` has no
conversion to `ValueTask`.

**Assertions on a task.** An assertion of `CodoMetis.TypeKit.Testing` on a `Task` or `ValueTask`,
such as `service.FindAsync(id).ShouldBeSome()`, fails the test only through the task it returns.
Left without `await`, the test passes whatever the task holds, and C# warns only in an `async`
method. CMTK0003 reports the line, naming the assertion. It also reports an assertion passed through
`ConfigureAwait` or `WaitAsync`, and one in a branch of a `?:`, `??` or `switch` expression, as it does
for a dropped result. The rule knows these assertions by the package's own assembly, so an extension of
yours on a pending result is left alone.

Handing assertions on doesn't hide them either. You get the report when you hand assertions to
`Task.WhenAll`, `Task.Run` or `Task.WhenEach` and drop what it returns. You get it for `Task.WhenAny` and
`Task.WaitAny` of them even when you wait, because those finish with the first task and never show a
failure. It covers an array of them, a `Select`, a query, an `async` lambda that awaits one, and a method
group such as `pending.Select(OptionAssertions.ShouldBeNone)`. `Task.WaitAll` throws the failures, so it is
silent. So is a loop over assertions that reads each one.

Nesting doesn't hide them. A `Task.WhenAny` inside a `Task.WhenAll` or a `Task.Run` is reported even when you
await the outer task, because that task succeeds with the failed assertion as its value:
`await Task.WhenAll(Task.WhenAny(first.ShouldBeNone(), second.ShouldBeNone()))` passes while both assertions
fail. `await await Task.WhenAny(…)` throws the first failure, so it is silent. A `catch` around an awaited
assertion in an `async` lambda hides the failure only when it can keep it. A `catch` that throws again, one for
another exception, such as `catch (OperationCanceledException)`, and one with a `when (false)` filter are
reported. A filter the rule can't work out, such as `when (Expected(e))`, counts as catching the failure.

**Collections.** A collection of results is dropped as silently as one result:

```csharp
await Task.WhenAll(ids.Select(orders.CancelAsync));                 // CMTK0003: a Result[] nobody reads
await Task.WhenAll(orders.CancelAsync(first), orders.CancelAsync(second));   // CMTK0003
ids.Select(orders.Cancel).ToList();                                 // CMTK0003: a list of them, forgotten

var cancelFirst = orders.CancelAsync(first);
var cancelSecond = orders.CancelAsync(second);
await Task.WhenAll(cancelFirst, cancelSecond);                      // silent: both tasks still hold their results
```

A collection here is an array, or a type that is or implements `ICollection<T>` or
`IReadOnlyCollection<T>` (`List<T>`, `ImmutableArray<T>`, `IReadOnlyList<T>`). It holds results,
tasks of them, or key-value pairs whose value is one (`Dictionary<Guid, Result<...>>`,
`ids.ToDictionary(id => id, orders.Cancel)`). A tuple that holds one, `(Result<...>, int)`, follows
the same rule.

It is reported when the statement made the results in it:

- **a call in the statement** returns a result or a task of one;
- **a method group** of such a method is passed on;
- **the call that returns the collection** was given no result and made them itself, as
  `orders.CancelAll(ids);` does.

A call given results that something still holds only passes them on, and is silent: `Task.WhenAll`
over tasks in variables, fields or parameters, or `pending.ToList()`.

A lazy `IEnumerable<T>`, such as a `Select` nobody enumerates, has made nothing yet. CA1806 reports a
LINQ result that is dropped. A lazy sequence of results that a call returns without being given any,
`orders.CancelEach(ids)`, makes them as it is enumerated. So `orders.CancelEach(ids).ToList();` is
reported, and so is `await orders.CancelEachAsync(ids).ToListAsync();`.

**Waiting and loops.** Waiting for a task drops its result as surely, and so does a loop that never
reads what it walks:

```csharp
orders.CancelAsync(id).Wait();                                   // CMTK0003: blocks until the Result exists, then forgets it
Task.WaitAll(ids.Select(orders.CancelAsync));                    // CMTK0003: the tasks become plain ones
await foreach (var outcome in orders.CancelEachAsync(ids)) { }   // CMTK0003: every Result, read by nobody
await foreach (var _ in orders.CancelEachAsync(ids)) { }         // a variable named _ says the drop is meant
```

- **`Wait`** is reported on a task the expression made, whether the statement drops the `bool` a
  timeout overload returns or an `if` reads it. On a `?:`, `??` or `switch` expression, each branch's
  call is reported, as when you drop it.
- **`Task.WaitAll` and `Task.WaitAny`** take plain tasks. So tasks of results that the statement made
  are converted and their results dropped, as one task's conversion is. That includes an array you
  write in the call, `Task.WaitAll(new[] { orders.CancelAsync(first), orders.CancelAsync(second) })`. An
  explicit cast to the plain tasks' type says you mean that drop.
- **`Task.WhenAny`** finishes with one of the tasks you give it, so every other result is lost. A
  `WhenAny` of tasks the statement made is reported whether you drop it, await it, wait for it or return
  it as a plain `Task`. Of tasks you still hold, it hands back one of yours, and is silent as long as
  you read them again (see below).
- **`Task.WhenEach`** of tasks the statement made, dropped, is reported as a sequence of results.
- **A `foreach` or `await foreach`** is reported when its header made the results, by the rule above,
  and its body never reads the iteration variable.

Tasks and collections that something still holds keep their results, and are silent.

**Tasks you hold and never read again.** Holding a task keeps its result only if you read it again.
CMTK0003 warns where nothing reads the tasks you hold but a `Task.WhenAny`, `Task.WhenEach` or
`Task.WaitAny` whose answer you drop:

```csharp
var cancelFirst = orders.CancelAsync(first);
var cancelSecond = orders.CancelAsync(second);
await Task.WhenAny(cancelFirst, cancelSecond);         // CMTK0003 (a Warning): neither Result is ever read

var cancel = orders.CancelAsync(id);
var timeout = Task.Delay(TimeSpan.FromSeconds(5));
if (await Task.WhenAny(cancel, timeout) == cancel)
    Handle(await cancel);                              // silent: you read the task again
```

This one is a Warning, not an Error. Code from 2.3.0 can contain it, and within 2.x an Error never
reports more of that code. `#pragma warning disable CMTK0003` and `dotnet_diagnostic.CMTK0003.severity`
cover the Warning and the Error alike.

It looks at tasks in a local or a private field, alone or in an array or a list, when every task in
them was made right there: by a call that returns a task of a result, or by an assertion of
`CodoMetis.TypeKit.Testing`. The answer counts as dropped when you drop the `WhenAny`, await it as a
statement, return it as a plain `Task` or call `Wait()` on it, and when an `await foreach` over
`WhenEach` never reads its variable. `WaitAny` only gives you an index, so it always counts. Read the
task anywhere else, use the winner, or discard the task with `_ =`, and it is silent. A task that came
from somewhere else, such as a parameter, is left alone, and so is a field that isn't private or whose
class is `partial`, since something you can't see from here may still read it.

**Taps.** `Tap`, `TapAsync`, `TapError` and `TapErrorAsync` return their receiver unchanged, and so do
the `Task` continuations `TapAsync` and `TapErrorAsync`. So these are silent on a variable, parameter
or field: `result.Tap(log);`, `await pending.TapAsync(log);`, a chain of them
(`result.Tap(log).TapError(warn);`), and one on what a held task completes with
(`(await pending).Tap(log);`). So is such a tap returned as a plain `Task`,
`Task Log() => pending.TapAsync(log);`, or waited for. `Find(id).Tap(log);` drops the result and is
reported, and so is `Find(id).Tap(log).TapError(warn);`.

**Good to know**

- **Out of reach: a lazy sequence drained by a call that reads none of it.**
  `orders.CancelEach(ids).Count();` isn't reported. The call is given the sequence, and nothing in its
  signature tells a count from a read. Enumerate it with a loop that reads each result, or discard
  the count with `_ =`.

## CMTK0004

`IValueObjectMaterializer<,>.Materialize` and `ValueObjectConverter<,>.Materialize` rebuild a value
object without `Create`, for rows your application stored itself. Anywhere else, they let input past
the rules.

- **The EF Core package's own call** is compiled into that package.
- **The compiled model EF generates in your project** is generated code, which the rule doesn't
  report.
- **A test that means it** suppresses the rule where it calls `Materialize`.

## CMTK0005

```csharp
var ids = new OrderId[count];                // CMTK0005: count default instances
OrderId[] kept = [.. rows.Select(r => OrderId.From(r.Id))];   // built from values
```

`stackalloc`, `GC.AllocateUninitializedArray`, `GC.AllocateArray` and `Array.Resize` are reported
too, and so are `Array.CreateInstance` and `Array.CreateInstanceFromArrayType` when a `typeof` names
the element, and `ArrayPool<T>.Rent`. A `Type` held in a variable could be anything, so it isn't
reported. A list counts too: `CollectionsMarshal.SetCount(ids, count)` on a `List<OrderId>` makes room
for `count` items without putting one there. `Array.Resize` and `SetCount` add default slots whenever
the new size is larger, which the rule can't tell. A constant length or size of zero creates no slot, as
`new OrderId[0]` doesn't, and isn't reported. That holds for any one dimension: `new OrderId[0, count]`
holds no element either.

A builder counts too: `builder.Count = count` on an `ImmutableArray<OrderId>.Builder` adds a default
item for each one the count grows by. `builder.Count += n` and `builder.Count++` are reported as well.
`builder.Count = 0`, `builder.Count--` and `builder.Count -= n` take items away, so they aren't.

Clearing is reported too, because it puts `default` back into slots that held values:

```csharp
Array.Clear(kept);                           // CMTK0005: every slot holds a default OrderId again
kept.AsSpan().Clear();                       // CMTK0005: the same, through a span
```

`Array.Clear(kept, index, 0)` clears nothing and isn't reported. An array you hold as a plain `Array`
could be anything, so it isn't reported either. To hand a rented array back clean,
`ArrayPool<OrderId>.Shared.Return(kept, clearArray: true)` isn't reported.

It's a warning, because an array filled in a loop straight after it is created is correct, and the
rule can't tell it from one that isn't.

## CMTK0006

The CS8618 that nullable analysis doesn't give structs:

```csharp
public sealed class Order
{
    public OrderId Id { get; set; }            // CMTK0006: new Order { } and JSON without "id" leave it default
    public required CustomerId Customer { get; set; }   // required: silent
}
```

A parameterless constructor that isn't public is exempt, since EF Core and the serializers create the
object through it and then set the properties. `required` works with EF Core's compiled model and
precompiled queries, and makes System.Text.Json reject a document without the property. A Blazor
component's `[Parameter]` of a value-object type is reported too, and `required` works there.

An explicit interface implementation is assigned the only way a class can reach it, through a cast:
`((IHasId)this).Id = id` in every constructor keeps it quiet. A local that holds `this` isn't
followed, so `IHasId self = this; self.Id = id;` is still reported.

A constructor assigns what it runs itself: an assignment inside a lambda or a local function counts only for a local
function the constructor calls by name. `Complete = () => Id = id;` sets nothing until someone
calls `Complete`, so `Id` is reported.

The message suggests `required` only where it compiles. That leaves out a get-only property or a
`readonly` field (CS9034), and a member, or a setter, less visible than the class (CS9032). There the
message says to initialize the member or assign it in every constructor.

A `required` member is set by every object initializer, except behind a constructor marked
`[SetsRequiredMembers]`, which promises to set it instead:

```csharp
public sealed class Order
{
    [SetsRequiredMembers] public Order() { }   // CMTK0006 on Id: the constructor promises, and does not
    public required OrderId Id { get; init; }
}
```

## CMTK0007

`FromKnownGood` throws on a value that breaks the rules. That is right for a constant, and wrong for
input, where a request that fails validation becomes an exception.

The rule reports a value that comes straight from a parameter of the enclosing method or lambda
(`input`, `request.Email`, `args[0]`). It sees through `!` and parentheses, an argument passed by
position or by name, and both `Email.FromKnownGood(...)` and, under `using static`,
`FromKnownGood(...)`. A value the code produced itself isn't reported, nor is a parameter copied into
a local first.

It's Info, shown as a suggestion in the IDE, because a test theory's parameters are reported too.

## CMTK0008

`OrderId == CustomerId` doesn't compile, which is what the types are for. Unwrapping both sides
compiles, and brings back the bug they prevent:

```csharp
orders.Where(o => o.CustomerId.Value == product.Id.Value);  // CMTK0008: a customer id against a product id
orders.Where(o => o.CustomerId == customer.Id);             // what was meant
```

Reported: `==`, `!=`, the ordering operators, `a.Value.Equals(b.Value)` and `CompareTo`, a comparison
argument after the value included (`a.Value.Equals(b.Value, StringComparison.Ordinal)`). Also the
forms that take both values: `string.Equals`, `string.Compare`, `string.CompareOrdinal`,
`object.Equals` and `EqualityComparer<T>.Default.Equals`. Analyzers such as Meziantou's MA0006
rewrite `==` into those. The value is read through `.Value`, `?.Value`, `GetValue()` or
`ValueOrNull()`.

**Joins.** A join compares its two keys. `on o.Id equals c.Id`, an order id against a customer id,
doesn't compile, and unwrapped it does:

```csharp
var wrong = from o in orders join c in customers on o.Id.Value equals c.Id.Value select o;  // CMTK0008: an order id joined to a customer id
var meant = from o in orders join c in customers on o.CustomerId equals c.Id select o;      // what was meant
orders.Join(customers, o => o.Id.Value, c => c.Id.Value, (o, c) => o);                     // CMTK0008
```

Query syntax is reported, with or without `into`. So are `Join`, `GroupJoin`, `LeftJoin`,
`RightJoin` and .NET 11's `FullJoin` of `Enumerable`, `Queryable` and `AsyncEnumerable`, when their
two key selectors each return such a value. That includes the joins that return tuples. A composite
key, `new { ... }` or a tuple, isn't looked into.

**`Equals(object)`.** Two value objects of different types, compared without unwrapping, compile
through `Equals(object)` and are never equal. That is the same bug:

```csharp
if (order.Id.Equals(customerId)) { /* never */ }            // CMTK0008
if (Equals(order.Id, customerId)) { /* never */ }           // CMTK0008
```

Not reported: two of one type, a value object or its value against a raw value, and an explicit
cast, which says the conversion is deliberate.

## CMTK0009

CMTK0001 sees `default` written out. These calls write it for you when they find nothing, and hand
back an instance no factory made:

```csharp
var code = ProductCode.TryFrom(input).OrDefault();   // CMTK0009: a ProductCode that never passed Create
var first = ids.FirstOrDefault();                    // CMTK0009: an OrderId nobody made, for an empty list
```

| Call | Instead |
|---|---|
| `Enumerable.FirstOrDefault`, `LastOrDefault`, and `ImmutableArray`'s own | `FirstOrNone`, `LastOrNone`, which return an `Option`, or the overload that takes a default value |
| `Enumerable.SingleOrDefault`, and `ImmutableArray`'s own | `SingleOrNone`, which returns an `Option` and still throws for more than one, or the overload that takes a default value |
| `Enumerable.DefaultIfEmpty`, and `ImmutableArray`'s own | the overload that takes a default value |
| `Enumerable.ElementAtOrDefault`, and `ImmutableArray`'s own | `ElementAtOrNone(index)` |
| `Queryable.FirstOrDefault`, `SingleOrDefault`, `ElementAtOrDefault` | `FirstOrNone`, `SingleOrNone`, `ElementAtOrNone`, which ask the query for one element (two for `SingleOrNone`), or the nullable projection below |
| `Queryable.LastOrDefault`, `DefaultIfEmpty` | select a nullable first, `Select(x => (OrderId?)x).LastOrDefault()`, which a query provider translates |
| EF Core's `FirstOrDefaultAsync`, `SingleOrDefaultAsync` | `FirstOrNoneAsync`, `SingleOrNoneAsync` of `CodoMetis.TypeKit.EntityFrameworkCore`, named where the project references it, or the nullable projection |
| EF Core's `LastOrDefaultAsync`, `ElementAtOrDefaultAsync` | the same nullable projection, `Select(x => (OrderId?)x).LastOrDefaultAsync()`. EF Core has no overload that takes a default value |
| `FirstOrDefaultAsync`, `LastOrDefaultAsync`, `SingleOrDefaultAsync`, `DefaultIfEmpty` on an `IAsyncEnumerable<T>` | the overload that takes a default value |
| `ElementAtOrDefaultAsync` on an `IAsyncEnumerable<T>` | the nullable projection |
| `Find`, `FindLast` of a `List<T>`, an array (`Array.Find`) or an `ImmutableList<T>` | `FirstOrNone(predicate)`, `LastOrNone(predicate)` |
| `Nullable<T>.GetValueOrDefault()` | `GetValueOrDefault(fallback)`, or check `HasValue` |
| `dictionary.GetValueOrDefault(key)`, an immutable dictionary's included | `GetValueOrNone(key)`, which returns an `Option`, or pass a default value |
| `Activator.CreateInstance<T>()`, `Activator.CreateInstance(typeof(T))`, `RuntimeHelpers.GetUninitializedObject(typeof(T))` | one of the type's factories |
| `Option<T>.OrDefault()` | `Or(fallback)` or `Match`, which say what `None` becomes |
| `LeftJoin`, `RightJoin`, and .NET 11's `FullJoin` on a sequence or an `IAsyncEnumerable<T>`: `LeftJoin`'s inner element when an outer one has no match, `RightJoin`'s outer element, either of `FullJoin`'s | wrap that side's elements in an `Option` before the join, `inner.Select(Option.Some)`. A `default` `Option` is `None`, so no match reads as `None` |
| `Queryable.LeftJoin`, `RightJoin`, `FullJoin` | select a nullable first, `inner.Select(x => (OrderId?)x)`, so no match is null. EF Core translates it under `LEFT JOIN`, and EF Core 11 under `FULL JOIN` too (checked with 11.0.0-rc.3.26522.148) |

The element type is judged as CMTK0001 judges a `default`: a value object, `Option`, `Result`,
`[RequireCustomInitialization]` struct, or a type parameter constrained to be one. For the
asynchronous forms, it is the type the task returns. For a join, it is the element of the side with
no match, and each such side is a warning of its own: a `FullJoin` of two value objects gets two.

Not reported: an overload given a default value, an element type whose default is null or an
ordinary value, the side of a join that always has an element (`LeftJoin`'s outer, `RightJoin`'s
inner), `Join` and `GroupJoin`, which have no side without a match, and an `Option` element of a
join, whose `default` is `None`. EF Core's forms are recognised in any project that references EF
Core.

It's a warning, because code that checks the sequence isn't empty first is correct, and the rule
can't tell.

### A condition that reads every row

CMTK0009 also warns when a lookup on a query would read the whole table:

```csharp
Func<Order, bool> isOpen = o => o.Open;
var first = db.Orders.FirstOrNone(isOpen);           // CMTK0009: binds to the IEnumerable<T> overload and reads every row
var found = db.Orders.FirstOrNone(o => o.Open);      // the database runs the condition and returns one row
```

`FirstOrNone`, `SingleOrNone` and `FirstOrError` on an `IQueryable<T>` take the condition as an
`Expression<Func<T, bool>>`, which the database runs. A delegate is no expression. So the call binds to
the overload on `IEnumerable<T>`, which reads every row and runs the condition in memory. The rule
reports that call, and its message names the overload it fell to.

Reported, on any receiver that is a query (`IQueryable<T>`, a `DbSet<T>`, a type parameter constrained
to one), when the condition is:

- a `Func<T, bool>` in a variable, a parameter, a field or a property;
- a method group, such as `IsOpen`;
- an anonymous method, `delegate (Order o) { ... }`;
- a call that returns a `Func`, or a lambda cast to one.

`LastOrNone` and `LastOrError` are reported as well. On a query they don't compile with a lambda, and a
delegate there reads every row in the same way.

To fix it, write the condition as a lambda at the call, or hold it as an `Expression<Func<T, bool>>`.
To read every row on purpose, call `AsEnumerable()` first, and the rule stays silent.

**Good to know**

- **A query held as an `IEnumerable<T>` is a sequence to the rule.** Once your code converts it, the
  rule can't tell that a query is underneath, so `IEnumerable<Order> all = db.Orders;` followed by
  `all.FirstOrNone(isOpen)` isn't reported.
- **There is no code fix.** The fix depends on your condition. A method group wrapped in a lambda
  binds to the query's overload, but the database can't run your method, so EF Core throws when the
  query runs.

## CMTK0010

Put an attribute on a type parameter to ask for what C# can't, such as an abstract or a sealed type.
This rule fails the build wherever a type argument breaks it. The guide
[Type constraints](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/main/docs/type-constraints.md)
walks through them with examples.

C# has `where T : class`, `struct`, `new()` and a base type, but no `where T : abstract`, `sealed` or
`record`. A generic whose argument must be an abstract record, such as the command family of an
aggregate, gets no help from the compiler, and a closed type that breaks it compiles.

The rule reports the use at the argument, where one is written. Where the arguments are inferred, it
reports the call, or the method group that takes them from the delegate it converts to
(`Action<PlaceOrder> run = Runner.Run;`). A method the compiler calls by pattern is reported where the
pattern is: the `foreach`'s collection, the `await`, the deconstruction, the positional pattern or the
collection expression.

```csharp
public abstract class Decider<[Abstract] TCommand, [Record] TEvent> { }

public sealed record PlaceOrder : Command;

public sealed class OrderDecider : Decider<PlaceOrder, OrderPlaced> { }   // CMTK0010: PlaceOrder is not abstract

public abstract class Leaky<TCommand> : Decider<TCommand, OrderPlaced> { }           // CMTK0010: TCommand does not carry [Abstract]
public abstract class Sound<[Abstract] TCommand> : Decider<TCommand, OrderPlaced> { }
```

| Attribute | Accepts | A forwarding type parameter satisfies it when |
|---|---|---|
| `[Abstract]` | an abstract class or record, a `closed` one included; not an interface | it carries `[Abstract]` or `[ClosedHierarchy]`, since a closed class is abstract; no C# constraint proves it |
| `[Sealed]` | a sealed class or record, a struct, an enum, a delegate, an array | it carries `[Sealed]`, is constrained to `struct` or `unmanaged`, or is bound (`where T : U`) to a parameter that proves `[Sealed]` |
| `[Record]` | a record class or record struct | it carries `[Record]`, or is bound to a record or to a parameter that proves `[Record]`: only records derive from records |
| `[Concrete]` | a class, record or struct that is not abstract, static or an interface, an enum, a delegate, an array; no constructor is demanded, unlike `new()` | it carries `[Concrete]`, is constrained to `new()`, or proves `[Sealed]`: a sealed type is never abstract |
| `[Interface]` | an interface; not a class implementing one | it carries `[Interface]`; `where T : IContract` admits every implementer |
| `[Unsealed]` | a class or record class that is neither sealed nor static, abstract included; not an interface, which is implemented rather than derived from, nor a struct. Until 3.0.0 also `Enum`, `Delegate`, `MulticastDelegate`, `ValueType` and `Array`, which nothing can derive from, and a `closed` class, which only its own assembly can derive from | it carries `[Unsealed]`; `class` and a class bound admit a sealed subclass |
| `[ValueObject]` | a type implementing `IValue<T>` or `IValidatedValue<TSelf, T, TFault>` for any `T`, struct or class, through any interface; not an interface, even one deriving from a marker | it carries `[ValueObject]`, or is bound to a marker, to a type implementing one, or to a parameter so bound, beside `struct`, `unmanaged`, `new()` or a class bound, since `where T : IValue<int>`, and `class` beside it, admit `IValue<int>` itself |
| `[ClosedSet]` | a type implementing `IClosedSet<TSelf>`, a fault set (`IFaultSet<TSelf>`) included | it carries `[ClosedSet]`, or is bound to `IClosedSet<TSelf>`, to a closed set, or to a parameter so bound |
| `[FlagsEnum]` | an enum marked `[Flags]` | it carries `[FlagsEnum]`; `Enum` admits a plain enum, and no bound names an enum |
| `[ReadOnlyStruct]` | a `readonly struct` or `readonly record struct`, the primitives included; not a mutable struct, an enum or a class | it carries `[ReadOnlyStruct]`; `struct` and `unmanaged` admit a mutable struct |
| `[UnionType]` | a C# 15 union, declared with `union` or as a type marked `[Union]` that implements `IUnion`, struct or class; not a type that implements `IUnion` without `[Union]`, nor a nullable union | it carries `[UnionType]`; `where T : IUnion` admits a type that is no union |
| `[ClosedHierarchy]` | a C# 15 `closed` class or record; not a subtype of one, nor another abstract class | it carries `[ClosedHierarchy]`; a closed class as a bound admits its subtypes |

A type parameter you pass as the argument must carry the attribute itself, or be constrained so that
no argument can break it, as the table's last column says. Otherwise the requirement would end at the
first forwarding parameter, and `Sound<PlaceOrder>` would never be reported.

The rule also checks these uses:

- **A generic attribute**, `[Handles<PlaceOrder>]`, is a use like any other.
- **A member of a C# 14 extension block** with a constrained type parameter,
  `extension<[Concrete] T>(T value)`. Its argument comes from the receiver, so `handler.Go()`,
  `handler.Count`, `Handler.Make()`, a method group and an operator are reported at the use. Where
  the arguments are written, the block's come first (`handler.Take<Handler, PlaceOrder>(order)`).
- **A method that implements an interface's method** carries its constraint, a static method
  implementing a `static abstract` one included. So does a base class's method that implements the
  interface for a derived class, when it is reached through the derived class, a type parameter
  constrained to it, or `base.` inside it.

These are never reported:

- the open generic inside its own body;
- an unbound `typeof(Decider<,>)`;
- a `nameof(Decider<PlaceOrder, OrderPlaced>)`, which uses no argument;
- a type argument that doesn't exist, which is the compiler's error.

Reflection, `MakeGenericType`, is out of reach, and the attributes carry no run-time check.

**Kinds of type.** Six of the attributes ask for a kind of type:

```csharp
public sealed class Proxy<[Interface] TContract> { }                 // DispatchProxy.Create<TContract, TProxy> throws for a class
public sealed class LazyLoaded<[Unsealed] TEntity> { }               // a proxy derives from the entity
public sealed class Lookup<[ValueObject] TKey, TValue> { }           // a key that is a value object of any wrapped type
public sealed class Legend<[ClosedSet] TMember> { }                  // a closed set, whatever its members carry
public sealed class Permissions<[FlagsEnum] TRights> { }             // values that combine
public sealed class Slot<[ReadOnlyStruct] TValue> { }                // read through `in` without a defensive copy

public interface IOrders { }
public sealed class Orders : IOrders { }
public struct Cursor { public int Position; }
public readonly partial record struct AccountNumber : IValue<string>;
public sealed partial class Tier : IClosedSet<Tier> { public static readonly Tier Basic = new(); }

public static class Kinds
{
    public static Proxy<IOrders> Contract = new();
    public static Proxy<Orders> Implementer = new();                 // CMTK0010: Orders is not an interface
    public static LazyLoaded<Orders> Sealed = new();                 // CMTK0010: Orders is not a class that can be derived from
    public static Lookup<AccountNumber, string> Keyed = new();
    public static Lookup<Guid, string> Bare = new();                 // CMTK0010: Guid is not a value object (IValue<T>)
    public static Legend<Tier> Tiers = new();
    public static Legend<DayOfWeek> Days = new();                    // CMTK0010: DayOfWeek is not a closed set (IClosedSet<TSelf>)
    public static Permissions<FileAccess> Combined = new();          // FileAccess is marked [Flags]
    public static Permissions<DayOfWeek> Plain = new();              // CMTK0010: DayOfWeek is not an enum marked [Flags]
    public static Slot<DateOnly> Pinned = new();
    public static Slot<Cursor> Mutable = new();                      // CMTK0010: Cursor is not a readonly struct
}
```

`[ValueObject]` and `[ClosedSet]` say what no `where T : IValue<?>` can: the marker interface with any
type argument. A static class as a type argument is the compiler's error (CS0718), never this rule's.

**Unions and closed classes.** On .NET 11, two more attributes ask for C# 15's kinds. `[UnionType]`
takes a union, and `[ClosedHierarchy]` takes a `closed` class or record. Those are the types whose
cases or subtypes a `switch` covers in full:

<!-- not compiled: C# 15, which the samples' net10.0 project doesn't compile; the smoke test's net11 consumer builds this block (Consumers/net11/Guard.cs), and UnionConstraintTests holds each answer -->
```csharp
public sealed record Cat;
public sealed record Dog;
public union Pet(Cat, Dog);
public struct Boxed : IUnion { public object? Value => null; }   // IUnion is in System.Runtime.CompilerServices

public closed record Shape;
public sealed record Circle(double Radius) : Shape;

public sealed class Cases<[UnionType] TUnion> { }            // a switch over TUnion covers every case
public sealed class Variants<[ClosedHierarchy] TRoot> { }    // a switch over TRoot covers every subtype

public static class Kinds
{
    public static Cases<Pet> Pets = new();
    public static Cases<Boxed> Boxes = new();                // CMTK0010: Boxed is not a union
    public static Variants<Shape> Shapes = new();
    public static Variants<Circle> Circles = new();          // CMTK0010: Circle is not a closed class or record
}
```

- **The compiler decides what a union is.** `[UnionType]` accepts a union declared with `union`, and a
  type marked `[Union]` that implements `IUnion`. Implementing `IUnion` alone doesn't make a type a
  union, and neither does `Pet?`.
- **A subtype of a closed class isn't closed.** `[ClosedHierarchy]` rejects `Circle`, though `Circle`
  derives from `Shape`.
- **A closed class is abstract.** So a type parameter you pass on with `[ClosedHierarchy]` also
  satisfies `[Abstract]`.
- **The other attributes see what the type is declared as.** A union is a struct: `[Sealed]` and
  `[Concrete]` accept it, and `[ReadOnlyStruct]` accepts a `readonly union` only. A closed class is an
  abstract class: `[Abstract]` accepts it, and `[Concrete]` and `[Sealed]` reject it. `[Unsealed]`
  accepts it until 3.0.0, though only its own assembly can derive from it.

The attributes are in the base package on every target. So a `net10.0` library can declare a
`Cases<[UnionType] TUnion>`, and a `net11.0` application gets the check when it passes its union. The
check needs the C# 15 compiler of the .NET 11 SDK, which is the only one that compiles a union.

**Two parameters apart.** Two more attributes constrain two parameters against each other:

- **`[Distinct]`**, on each of two parameters of one generic, says their arguments are different
  types.
- **`[Unrelated]`** says neither derives from, implements, boxes to or is the other. It implies
  `[Distinct]`.

A breach is reported once, at the later of the two arguments. A pair that carries one of each is held
to the stricter.

```csharp
public sealed class Mapping<[Distinct] TFrom, [Distinct] TTo> { }

public sealed class Either<[Unrelated] TLeft, [Unrelated] TRight>   // an implicit conversion from each side
{
    public static implicit operator Either<TLeft, TRight>(TLeft left) => new();
    public static implicit operator Either<TLeft, TRight>(TRight right) => new();
}

public class Pet { }
public sealed class Dog : Pet { }

public static class Pairs
{
    public static Mapping<Pet, Dog> Related = new();   // fine: different types, related or not
    public static Mapping<Dog, Dog> Same = new();      // CMTK0010: Dog is the same type as the argument for TFrom
    public static Either<Pet, Dog> Routed = new();     // CMTK0010: Dog derives from Pet; a Dog held as a Pet would take the left side
    public static Either<Pet, int> Fine = new();
}
```

| Attribute | Rejects | Two type parameters, or one and a type, are told apart when |
|---|---|---|
| `[Distinct]` | one symbol twice, nullable annotations aside; `dynamic` is `object` | both carry `[Distinct]` or `[Unrelated]` in one generic, whose closed uses are checked in turn; `struct`/`unmanaged` against `class` or a class bound other than `Enum`, which every enum meets; two class bounds neither deriving from the other; a type that breaks the parameter's C# constraints. A bound built from a type parameter is met by what the parameter is at each use, so `where T : IEquatable<T>` admits `int`, and two classes built from one, `Node<TA>` and `Node<TB>`, are compared by their definitions. A type built from a parameter, `List<T>` or `T[]`, is held as the parameter is: proved by another definition or rank, or by an argument no use can make the other's |
| `[Unrelated]` | an implicit identity, reference or boxing conversion either way: a base and a derived type, an interface and an implementer, `object` and anything, a struct and `ValueType`. A numeric or a nullable conversion is no relation, nor are two interfaces, though one type may implement both | both carry `[Unrelated]` in one generic, so a pair of one `[Unrelated]` and one `[Distinct]`, held to `[Unrelated]` at its closed uses, forwards only `[Distinct]`; `struct`/`unmanaged` against a class bound other than `object`, `ValueType` or `Enum`, or against such a type; two class bounds neither deriving from the other, compared by their definitions when built from a type parameter; for types built from a parameter, a struct against a class no value type boxes to, two structs never one, two classes of different chains, never two arrays, two delegates or an interface. `class` alone proves nothing, since `object` satisfies it |

A pair that isn't told apart is a breach, as a forwarding parameter without the attribute is, so the
requirement doesn't end at the first forwarding generic. One parameter alone with the attribute
constrains nothing. `Fault<T1, T2>` and `Fault<T1, T2, T3>` (CodoMetis.TypeKit) declare theirs
`[Distinct]`: with one type twice, every conversion and `Of` would be ambiguous.

## CMTK0011

Some types are created by a host through reflection: an endpoint, a module, an entity configuration.
They need a parameterless constructor. C# demands one only through `new()`, which demands a public
one, and only where a type parameter asks for it.

Put `[RequireParameterlessConstructor]` on the interface or base class once. The error then appears
on the type that lacks the constructor, in whichever project declares it, where the host would
otherwise have failed at run time.

```csharp
[RequireParameterlessConstructor]
public interface IEndpoint { void Map(IEndpointRouteBuilder app); }

[RequireParameterlessConstructor(ConstructorAccessibility.Internal)]
public abstract class Module { }

public sealed class OrderEndpoint(ILogger log) : IEndpoint   // CMTK0011: a primary constructor, so no parameterless one
{
    public void Map(IEndpointRouteBuilder app) { }
}

public sealed class Identity : Module;                       // CMTK0011: the implicit constructor is public, Module requires internal
```

- **A class that declares no constructor** has a public parameterless one, and satisfies `Public` as
  it is.
- **A wrong accessibility** is reported at the constructor, and the fix changes it there.
- **A missing constructor** is reported at the type, and the fix adds it.
- **A constructor whose parameters are all optional** is what `new Plugin()` calls until the class
  has a parameterless one. The fix adds one that chains to it with the defaults written out,
  `public Plugin() : this(retries: 3) { }`, so `new Plugin()` builds what it did. With a `params`
  array, or two such constructors, there is no fix.
- **A record or class with a primary constructor**, in any of its parts, gets no fix. Every other
  constructor of such a type chains to the primary one, with arguments only its author knows.
- **A type whose base `base()` can't reach** gets no fix either, since the added constructor calls
  `base()` implicitly. That is a base with only constructors that take arguments, one the type can't
  access, or two that `base()` could each be. Which constructor to chain to is the author's choice.
- **A struct or record struct is never reported.** It always has a public parameterless constructor,
  the implicit one or one it declares, and C# allows it no other (CS8958). It satisfies `Public` as
  it is, and no other accessibility can be asked of it.

The fix touches nothing but the constructor. Doc comments, attributes, comments and the members'
layout stay as written. The lines it adds are indented as the members are and end as the file's
lines do, and a type written on one line gets the constructor on that line.

The requirement reaches a type through any chain of base classes and interfaces. The attribute is
read from metadata, so the marked type can live in another package.

## CMTK0012

A closed set's `Match` takes one delegate per member, in the order the members are declared, so
every parameter has the same type. An argument by position binds to whichever member is declared at
that place. Reorder two members, and every such call swaps their branches and compiles as before. A
named argument follows its member, and a member renamed or removed fails the call.

```csharp
var label = status.Match(() => "Open", () => "On its way", () => "Cancelled");   // CMTK0012: by position
var named = status.Match(open: () => "Open", shipped: () => "On its way", cancelled: () => "Cancelled");
```

The code fix names each argument after the parameter it binds to now, so the call keeps its meaning.
A parameter is the member's name with its first letter lower-cased, and a keyword is escaped: a
member `New` is `@new:`. An overload the set declares itself, such as
`Match(Func<OrderStatus, string>)`, is its own and isn't reported.

## CMTK0013

The generators give each member of a closed set its name, and fill `All`, after the static field
initializers and before the static constructor's body. So two writes go wrong, and both compile:

- **A write in the static constructor's body** keeps the field pointing at an instance already named
  as another member.
- **A write in another field's initializer** gives one instance two names.

C# allows the write nowhere else.

```csharp
public sealed partial class OrderStatus : IClosedSet<OrderStatus>
{
    public static readonly OrderStatus Open = new();
    public static readonly OrderStatus Closed = new();

    static OrderStatus() { Open = Closed; }   // CMTK0013: Open now holds the instance named "Closed"
}
```

There, `OrderStatus.Closed.Match(open: ..., closed: ...)` takes the `open` branch, `Parse("Open")` is
written back as `"Closed"`, and `All[0]` isn't `Parse("Open")`.

An assignment, `??=`, a deconstruction, a `ref` or `out` argument and a `ref` taken to the member are
each reported. A static constructor that only reads the members, to build a lookup, is silent.

## CMTK0014

C# lets any number be an enum, and the package reads two enums of its own as one of their members. A
fault set's member of no kind compiles, and the host rejects it when it starts, where
`AddFaultResponses` maps the set. Before this rule, a `ConstructorAccessibility` that no member names
compiled, and CMTK0011 read it as `public` without a word. Both are reported where the value is
written:

```csharp
[RequireParameterlessConstructor((ConstructorAccessibility)7)]   // CMTK0014: no member, read as public
public interface IPlugin { }

public sealed partial class ImportFault : IFaultSet<ImportFault>
{
    public static readonly ImportFault Unreadable = new(default);   // CMTK0014: default is no FaultKind
    public static readonly ImportFault Duplicate = new(FaultKind.Conflict);

    private ImportFault(FaultKind kind) => Kind = kind;

    public FaultKind Kind { get; }
}
```

A folded constant is judged by the value it folds to, the one that reaches its use:
`(FaultKind)0 + 1` is `NotFound` and silent, and `~FaultKind.NotFound` is reported. A value only
compared, `kind == default`, a pattern or a `case`, is a guard and isn't reported.

The members are read from the enum itself, so a member that a newer base package adds is a member
here too. An enum of your application's own isn't this rule's job. A fault that no member names is
rejected where `ToHttpResult()` turns it into a response, and `WithRule` throws for one.

## CMTK0015

`[MemberName]` gives a closed set's member a name apart from its field. The generators read it where
they generate the set, and nothing else does. On an enum's member, or on a field of any other type,
the code compiles and the name changes nothing:

```csharp
public enum Stage
{
    Draft,
    [MemberName("in-review")] InReview,   // CMTK0015: Stage is no closed set, so the name is still InReview
}
```

Remove the attribute, or make the type a closed set, a `sealed partial class` that implements
`IClosedSet<TSelf>`. For an enum's name in JSON, System.Text.Json has its own
`[JsonStringEnumMemberName]`.

Inside a closed set the rule is silent. The generators check the attribute there themselves and fail
the build for what they can't take (CMTK1024).

One case inside a set is reported: the project references a CodoMetis.TypeKit.Generators older than
2.4.0. Those generators don't know the attribute and would name the member after its field. Update
the Generators package to the base package's version.

## Add Create

A type that declares `IValidatedValue<TSelf, T, TFault>` and has no `Create` fails to build with CS0535.
The package's fix for that error, **Add Create**, writes the method for you, as the [Generators
README](https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/main/src/CodoMetis.TypeKit.Generators/README.md#declare-a-value-object)
shows. It accepts every value until you add your rules. The types are spelled as your file names them,
so a type from a namespace the file doesn't import is qualified. `Create` goes in as the type's first
member, indented as the other members are. A declaration that ends in `;` gets a body.

The fix isn't offered in these cases:

- **`TSelf` is another type.** The value to return isn't this type's to build.
- **The type already has a `Create` that takes a `T`**, static or not. A second one wouldn't compile, so
  correct the one that's there.
- **The type's body is on one line and already holds members.** Put the body on lines of its own, and the
  fix is offered.

## Configuration

You set a rule's severity in `.editorconfig`, as usual: `dotnet_diagnostic.CMTK0001.severity = warning`.

No `.editorconfig` section reaches the C# generated for `.razor` and `.cshtml` files: not `[*.cs]`,
not `[*.razor]`, not even `[*]`. To set a severity there too, put the line in a `.globalconfig` file,
which applies to every file of the project.

**Why some rules are errors.** A rule is an error where the code is wrong whatever surrounds it:

- a `default` written out (CMTK0001);
- a value object nothing generates (CMTK0002);
- validation bypassed (CMTK0004);
- a type argument that breaks what its parameter declares (CMTK0010);
- a constructor a host will look for and not find (CMTK0011);
- branches bound to members by their order (CMTK0012);
- a member that answers to another's name (CMTK0013).

A result dropped without saying so (CMTK0003) is an error too. A drop that nothing depends on is
correct, and `_` says so in the code, where every reader sees it. These rules fail the build because
a warning on correct code is rare for them, and a missed one is a defect at run time.

The others are warnings, or Info for CMTK0007, because correct code can look the same and has nothing
but a suppression to say so:

- an array filled in a loop straight after it is created (CMTK0005);
- a member set in a second step, such as a component's `OnInitialized` (CMTK0006);
- a sequence known not to be empty (CMTK0009);
- a comparison of two identities that really are shared (CMTK0008).

**What a new version may change.** Within a major version, an update never makes an Error report code
that built before. A new Error rule, or an Error that reports more of the code you could already write,
waits for the next major version. A minor version may teach an Error a form that only its own new API can
write. In 2.3.0, CMTK0003 reports a `CodoMetis.TypeKit.Testing` assertion on a `Task` or `ValueTask` left
without `await`, and those assertions are new in 2.3.0. Your code from before the update can't contain
one, so it builds as before.

2.3.0 makes an exception for a few forms that code from before 2.3.0 can contain. Each one loses every
result, so the build points at a real bug. CMTK0003 now also reports these, for tasks of results:

- `Task.WhenAny` of tasks you don't hold, dropped, awaited, waited for or returned as a plain `Task`;
- a `Task.WhenEach` of them that you drop;
- `Wait()` on a `?:`, `??` or `switch` expression of them;
- an array of them that you write in a `Task.WaitAll` or `Task.WaitAny` call.

2.4.0 closes one more gap of that kind: CMTK0004 now also reports `Materialize` called on a generic value
object you wrote by hand, such as `Code<int>.Materialize(text)`. It skips the rules as it does on any other
value object, so call `Create` there.

Handle the results, or discard what you mean to drop with `_ =`. Only a gap found before a version's tag
is closed this way. After the tag, an Error that reports more of the code you could already write waits
for the next major version.

A Warning or an Info may learn more forms in a minor version, such as another method that returns a
default instance for CMTK0009, or CMTK0003's Warning on tasks you hold and never read again. In a build that treats warnings as errors, such an update can report code
that built before, as a newer compiler's warnings can.

## Generated code and Razor

The rules check the C# that the Razor compiler generates for a `.razor` or `.cshtml` file. Analyzers
skip generated code by default. These rules analyse it, and report what maps back to the markup
through its `#line` directives: `@code { OrderId _id = default; }` is CMTK0001 at that line of the
component.

Everything else that is generated stays unreported, as before: EF Core's compiled model (which calls
`Materialize`), source-generated JSON and regex code, and code under `#line hidden`.

Metalama compiles every project that reaches `CodoMetis.TypeKit.Generators`. There, source
generators, the Razor compiler among them, run after its transformation, and an ordinary analyzer
sees only the source, without the component's C#. So this package asks Metalama to run the rules on
the transformed code, where the component's C# is, through a `MetalamaTransformedCodeAnalyzer` item
that comes with the package. Nothing needs configuring.

## In the project that declares the value objects

The build runs the rules on the code as Metalama transformed it, where the members the generators
add exist. So every form below is reported in the declaring project too.

An IDE analyses as you type, without the generators. There, the members a value object of the same
project gets (`From`, `New`, `TryFrom`, `FromKnownGood`, `Revalidate`, `Value`) don't exist, so a
call to one doesn't bind. The rules recognise the forms below by the generated member's name on a
value object's type, which does bind, so they report there too:

- **CMTK0001:** every form, including a `default` beside an unbound call in a conditional, a switch
  arm or a collection element (`cond ? OrderId.From(g) : default`), whose type is taken from the
  whole expression. A local declared with `var` from a generated member
  (`var id = OrderId.New(); id = default;`) has no type there, and isn't seen.
- **CMTK0003:** `X.TryFrom(...)` and `x.Revalidate()` dropped as a statement, or as the whole body of a
  method, local function, accessor or lambda that returns nothing; a hand-written `X.Create(...)` in
  every form. A call chained onto an unbound one, such as `X.TryFrom(s).Tap(log)` or
  `X.Create(s).Map(c => c.Value)`, doesn't bind either, and isn't seen.
- **CMTK0006:** a constructor that chains with `this(OrderId.New())` is taken to chain to the one
  constructor that takes that many arguments. With none or several, it counts as assigning
  everything.
- **CMTK0007:** `X.FromKnownGood(...)`, and `FromKnownGood(...)` under a `using static` of its file, in
  every argument form.
- **CMTK0008:** `.Value` and its companions read from a receiver whose type is declared: a parameter,
  field, property or typed local. A `var` local initialized from a generated factory, or the factory
  call itself (`OrderId.From(g).Value`), has no type there, and isn't seen.
- **CMTK0009:** `X.TryFrom(...).OrDefault()`.

In every other project the generated members bind like any other, and every form is seen.

The analyzer resolves the types it looks for by symbol. So a type of your own named `IValue<T>` in
another namespace isn't mistaken for TypeKit's, and a value object that implements a marker through a
derived interface is still seen.
