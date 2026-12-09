namespace CodoMetis.TypeKit.Testing;

/// <summary>What the assertions share: how an outcome is named, and the two failures every shape has.</summary>
internal static class Outcomes
{
    public static void ThrowIfUninitialized<TOutcome>(ResultState state, string expected)
    {
        if (state == ResultState.Uninitialized)
            throw new TypeKitAssertionException(
                $"Expected {expected}, but the {Name<TOutcome>()} is uninitialized: a default instance, neither a success nor an error.");
    }

    public static void ThrowIfOtherError<TOutcome, TError>(TError actual, TError expected)
    {
        if (!EqualityComparer<TError>.Default.Equals(actual, expected))
            throw new TypeKitAssertionException($"Expected the error {Print(expected)}, but the {Name<TOutcome>()} is the error {Print(actual)}.", Cause(actual));
    }

    /// <summary>The exception an error is, or the case of a union error holds, for the failure's <see cref="Exception.InnerException"/>.</summary>
    /// <remarks>Its message names only its type and message (<see cref="Print{TError}"/>): a debugger or a test reaches the rest here.</remarks>
    public static Exception? Cause<TError>(TError error) => Printed(error) as Exception;

    /// <summary>
    /// What an error prints, and for a C# 15 union what the case it holds prints.
    /// </summary>
    /// <remarks>
    /// A union declares no <c>ToString()</c> unless its author writes one, so it prints its type's name, as
    /// <see cref="ValueType.ToString()"/> does: the failure named the union, which the outcome's name already
    /// says, and never the case (#331). A union that prints anything else has a <c>ToString()</c> of its own,
    /// and keeps it. A case that is a union is read the same way. The base package's refusals print a fault
    /// by the same rule (<c>FaultText</c> there, which is internal to it). An exception prints its type and message, as
    /// <see cref="Print(Exception)"/> says.
    /// </remarks>
    public static string? Print<TError>(TError error) => Printed(error) switch
    {
        Exception exception => Print(exception),
        var printed => printed?.ToString(),
    };

    /// <summary>
    /// An exception prints its type's name and its message in quotes, <c>TimeoutException ("The store did not answer.")</c>,
    /// then each inner exception along <see cref="Exception.InnerException"/> the same way, joined by <c> ---&gt; </c> as
    /// .NET joins them: never its stack
    /// trace, which its <c>ToString()</c> adds, and which is no part of the error a test compares (#397). An empty message
    /// prints the type alone. An <see cref="AggregateException"/>'s message already names each of its exceptions' messages.
    /// </summary>
    private static string Print(Exception exception)
    {
        var printed = new System.Text.StringBuilder();
        for (Exception? link = exception; link is not null; link = link.InnerException)
        {
            if (printed.Length > 0)
                printed.Append(" ---> ");

            printed.Append(Name(link.GetType()));
            if (!string.IsNullOrEmpty(link.Message))
                printed.Append(" (\"").Append(link.Message).Append("\")");
        }

        return printed.ToString();
    }

    /// <summary>The error itself, or the case a union error holds, read as <see cref="Print{TError}"/> describes.</summary>
    private static object? Printed<TError>(TError error)
    {
#if NET11_0_OR_GREATER
        object? printed = error;

        for (var depth = 0; depth < 8 && printed is System.Runtime.CompilerServices.IUnion { Value: { } held } && string.Equals(printed.ToString(), printed.GetType().ToString(), StringComparison.Ordinal); depth++)
            printed = held;

        return printed;
#else
        return error;
#endif
    }

    /// <summary>The task an asynchronous assertion awaits, refused when null: awaited, it was a <see cref="NullReferenceException"/> naming nothing.</summary>
    public static Task<T> Pending<T>(Task<T>? task, string paramName) => task ?? throw new ArgumentNullException(paramName, "The assertion was given no task to await.");

    /// <summary>
    /// <c>Result&lt;Order, OrderFault&gt;</c>, as the type is written in C# from outside its containing
    /// types: <c>Billing.Fault</c>, <c>Outer&lt;Int32&gt;.Inner</c>.
    /// </summary>
    public static string Name<T>() => Name(typeof(T));

    /// <remarks>
    /// A nested type's generic arguments are its containing types' and then its own, in one list, and a
    /// type nested in a generic one is generic without an arity of its own (<c>Inner</c>, not
    /// <c>Inner`1</c>): each name in the chain takes as many arguments as its own arity says.
    /// </remarks>
    public static string Name(Type type)
    {
        if (type.IsArray)
            return $"{Name(type.GetElementType()!)}[{new string(',', type.GetArrayRank() - 1)}]";

        if (type.IsGenericParameter)
            return type.Name;

        var arguments = type.IsGenericType ? type.GetGenericArguments() : [];
        var chain = new List<Type>();
        for (var link = type; link is not null; link = link.DeclaringType)
            chain.Insert(0, link);

        var taken = 0;
        return string.Join(".", chain.Select(link =>
        {
            var tick = link.Name.IndexOf('`', StringComparison.Ordinal);
            if (tick < 0) return link.Name;

            var arity = int.Parse(link.Name.AsSpan(tick + 1), System.Globalization.CultureInfo.InvariantCulture);
            var own = arguments.Skip(taken).Take(arity).Select(Name);
            taken += arity;
            return $"{link.Name[..tick]}<{string.Join(", ", own)}>";
        }));
    }
}
