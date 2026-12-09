namespace CodoMetis.TypeKit.Testing.Tests;

/// <summary>
/// An exception error prints its type and its message, and each inner exception's, never its stack trace, which its
/// <c>ToString()</c> printed into the failure's one-line message (#397). The exception stays the failure's
/// <see cref="Exception.InnerException"/>.
/// </summary>
public sealed class ExceptionErrorTests
{
    public sealed class OrderException(string message, Exception? inner = null) : Exception(message, inner);

    /// <summary>An exception whose name is generic and nested in a generic type, as <see cref="Outcomes.Name(Type)"/> prints it.</summary>
    public static class Store<TKey>
    {
        public sealed class RejectedException<TValue>(string message) : Exception(message);
    }

    /// <summary>Each shape an exception error comes in, with what a failure prints for it.</summary>
    private static readonly (string Shape, string Printed)[] Printed =
    [
        ("thrown", "ExceptionErrorTests.OrderException (\"Order 42 was not found.\")"),
        ("inner", "ExceptionErrorTests.OrderException (\"Order 42 was not found.\") ---> TimeoutException (\"The store did not answer.\")"),
        ("aggregate", "AggregateException (\"One or more errors occurred. (The store did not answer.) (Order 42 was not found.)\") ---> TimeoutException (\"The store did not answer.\")"),
        ("multi-line", "InvalidOperationException (\"First line.\nSecond line.\")"),
        ("empty", "InvalidOperationException"),
        ("generic", "ExceptionErrorTests.Store<Int32>.RejectedException<String> (\"Order 42 was refused.\")"),
    ];

    public static TheoryData<string, string> Shapes => [.. Printed];

    private static Exception Make(string shape) => shape switch
    {
        "thrown" => Thrown(() => throw new OrderException("Order 42 was not found.")),
        "inner" => Thrown(() => throw new OrderException("Order 42 was not found.", Thrown(() => throw new TimeoutException("The store did not answer.")))),
        "aggregate" => Thrown(() => throw new AggregateException(Thrown(() => throw new TimeoutException("The store did not answer.")), new OrderException("Order 42 was not found."))),
        "multi-line" => Thrown(() => throw new InvalidOperationException("First line.\nSecond line.")),
        "empty" => Thrown(() => throw new InvalidOperationException("")),
        "generic" => Thrown(() => throw new Store<int>.RejectedException<string>("Order 42 was refused.")),
        _ => throw new ArgumentOutOfRangeException(nameof(shape)),
    };

    private static Exception Thrown(Action @throw)
    {
        try
        {
            @throw();
        }
        catch (Exception exception)
        {
            return exception;
        }

        throw new InvalidOperationException("Nothing was thrown.");
    }

    /// <summary>Each assertion that prints an error, with the error it is given, the message it fails with and the exception it should keep.</summary>
    public static TheoryData<string> Assertions => ["value success", "command success", "value other error", "command other error", "value task success", "command task other error"];

    private static (TypeKitAssertionException Failure, Exception Kept) Fail(string assertion, Exception error)
    {
        var other = new InvalidOperationException("Expected.");
        var value = Result<string, Exception>.Error(error);
        var command = Result<Exception>.Error(error);

        Action act = assertion switch
        {
            "value success" => () => value.ShouldBeSuccess(),
            "command success" => () => command.ShouldBeSuccess(),
            "value other error" => () => value.ShouldBeError(other),
            "command other error" => () => command.ShouldBeError(other),
            "value task success" => () => Task.FromResult(value).ShouldBeSuccess().GetAwaiter().GetResult(),
            "command task other error" => () => Task.FromResult(command).ShouldBeError(other).GetAwaiter().GetResult(),
            _ => throw new ArgumentOutOfRangeException(nameof(assertion)),
        };

        return (Should.Throw<TypeKitAssertionException>(act), error);
    }

    [Theory]
    [MemberData(nameof(Shapes))]
    public void A_success_assertion_prints_the_type_and_message_only(string shape, string printed)
    {
        var error = Make(shape);
        error.ToString().ShouldContain(" at ");   // the stack trace a ToString() would have printed

        Should.Throw<TypeKitAssertionException>(() => Result<string, Exception>.Error(error).ShouldBeSuccess())
              .Message.ShouldBe($"Expected a success, but the Result<String, Exception> is the error {printed}.");
        Should.Throw<TypeKitAssertionException>(() => Result<Exception>.Error(error).ShouldBeSuccess())
              .Message.ShouldBe($"Expected a success, but the Result<Exception> is the error {printed}.");
    }

    [Theory]
    [MemberData(nameof(Shapes))]
    public void Another_error_prints_both_by_type_and_message(string shape, string printed)
    {
        var error = Make(shape);

        Should.Throw<TypeKitAssertionException>(() => Result<string, Exception>.Error(error).ShouldBeError(new TimeoutException("Expected.")))
              .Message.ShouldBe($"Expected the error TimeoutException (\"Expected.\"), but the Result<String, Exception> is the error {printed}.");
        Should.Throw<TypeKitAssertionException>(() => Result<Exception>.Error(error).ShouldBeError(Thrown(() => throw new TimeoutException("Expected."))))
              .Message.ShouldBe($"Expected the error TimeoutException (\"Expected.\"), but the Result<Exception> is the error {printed}.");
    }

    [Theory]
    [MemberData(nameof(Assertions))]
    public void Every_assertion_keeps_the_exception_and_no_stack_trace(string assertion)
    {
        foreach (var (shape, _) in Printed)
        {
            var (failure, kept) = Fail(assertion, Make(shape));

            failure.Message.ShouldNotContain(" at ", customMessage: $"{assertion}, {shape}");
            failure.Message.ShouldNotContain("End of inner exception", customMessage: $"{assertion}, {shape}");
            failure.InnerException.ShouldBeSameAs(kept, customMessage: $"{assertion}, {shape}");
        }
    }

    [Fact]
    public void An_error_that_is_no_exception_has_no_inner_exception() =>
        Should.Throw<TypeKitAssertionException>(() => Result<string, string>.Error("NotFound").ShouldBeSuccess())
              .InnerException.ShouldBeNull();

#if NET11_0_OR_GREATER
    [Fact]
    public void A_union_case_that_is_an_exception_prints_its_type_and_message()
    {
        var timeout = Thrown(() => throw new TimeoutException("The store did not answer."));
        Result<StoreFault> error = Result<StoreFault>.Error((TimeoutException)timeout);

        var failure = Should.Throw<TypeKitAssertionException>(() => error.ShouldBeSuccess());

        failure.Message.ShouldBe("Expected a success, but the Result<StoreFault> is the error TimeoutException (\"The store did not answer.\").");
        failure.InnerException.ShouldBeSameAs(timeout);
    }
#endif
}
