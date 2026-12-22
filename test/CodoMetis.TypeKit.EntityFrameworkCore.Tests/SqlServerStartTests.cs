using DotNet.Testcontainers.Containers;

namespace CodoMetis.TypeKit.EntityFrameworkCore.Tests;

/// <summary>
/// The start of a SQL Server container is tried again for a crash and for nothing else (issue 377). With stand-ins
/// for the container, so it runs on every machine: a real crash cannot be had on demand.
/// </summary>
public sealed class SqlServerStartTests
{
    private sealed class Container(Exception? failure) : IAsyncDisposable
    {
        public bool Disposed { get; private set; }

        public Task StartAsync() => failure is null ? Task.CompletedTask : Task.FromException(failure);

        public ValueTask DisposeAsync()
        {
            Disposed = true;
            return ValueTask.CompletedTask;
        }
    }

    private static ContainerNotRunningException Crash(int number) => new($"c{number}", "", $"crash {number}", 1, null);

    private static async Task<(Container? Started, List<Container> Made, Exception? Failure)> StartAsync(params Exception?[] failures)
    {
        var made = new List<Container>();
        try
        {
            var started = await SqlServerStart.FirstThatStartsAsync("the-image", () =>
            {
                made.Add(new Container(failures[made.Count]));
                return made[^1];
            }, container => container.StartAsync());
            return (started, made, null);
        }
        catch (Exception failure)
        {
            return (null, made, failure);
        }
    }

    [Fact]
    public async Task A_server_that_starts_is_the_only_one_made()
    {
        var (started, made, _) = await StartAsync(failures: [null]);

        started.ShouldBe(made.ShouldHaveSingleItem());
        started!.Disposed.ShouldBeFalse();
    }

    [Theory, InlineData(1), InlineData(2)]
    public async Task A_server_that_crashes_is_replaced_by_a_fresh_one(int crashes)
    {
        var (started, made, _) = await StartAsync([.. Enumerable.Range(1, crashes).Select(Crash), null]);

        made.Count.ShouldBe(crashes + 1);
        started.ShouldBe(made[^1]);
        made.Select(container => container.Disposed).ShouldBe([.. Enumerable.Repeat(true, crashes), false]);
    }

    [Fact]
    public async Task Three_crashes_in_a_row_fail_with_the_last_ones_output()
    {
        var (_, made, failure) = await StartAsync(Crash(1), Crash(2), Crash(3), null);

        made.Count.ShouldBe(SqlServerStart.Attempts);
        made.ShouldAllBe(container => container.Disposed);
        failure.ShouldBeOfType<InvalidOperationException>().Message.ShouldContain("the-image");
        failure!.InnerException.ShouldBeOfType<ContainerNotRunningException>().Message.ShouldContain("crash 3");
    }

    [Fact]
    public async Task Any_other_failure_is_not_tried_again()
    {
        var timeout = new TimeoutException("never ready");
        var (_, made, failure) = await StartAsync(timeout, null);

        made.ShouldHaveSingleItem().Disposed.ShouldBeTrue();
        failure.ShouldBeSameAs(timeout);
    }
}
