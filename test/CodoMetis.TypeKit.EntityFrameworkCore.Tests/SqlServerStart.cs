using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;

namespace CodoMetis.TypeKit.EntityFrameworkCore.Tests;

/// <summary>
/// How a SQL Server container is made and started, for the EF Core tests and the SQL Server facts, which link this
/// file: a server that crashes while it starts is replaced by a fresh one, and three crashes in a row fail.
/// </summary>
/// <remarks>
/// SQL Server 2025's image crashes in about 2 of 100 starts, and in 8 of 100 when several start together, before it
/// opens its log (KB-097). One such crash failed the 226 tests that share the container (issue 377). Nothing else is
/// tried again: a missing Docker, an image that cannot be pulled or a server that never gets ready fails at once.
/// </remarks>
internal static class SqlServerStart
{
    public const int Attempts = 3;

    public const string Password = "TypeKit-2026!";

    /// <summary>
    /// A started container of the image <paramref name="imageVariable"/> names or of <paramref name="defaultImage"/>.
    /// Started by its log line: Testcontainers' module waits through <c>sqlcmd</c>, which Azure SQL Edge's image has not.
    /// </summary>
    public static Task<IContainer> StartAsync(string imageVariable, string defaultImage)
    {
        var image = Environment.GetEnvironmentVariable(imageVariable) is { Length: > 0 } named ? named : defaultImage;

        return FirstThatStartsAsync(image, () => new ContainerBuilder(image)
                                                 .WithEnvironment("ACCEPT_EULA", "Y")
                                                 .WithEnvironment("MSSQL_SA_PASSWORD", Password)
                                                 .WithPortBinding(1433, assignRandomHostPort: true)
                                                 .WithWaitStrategy(Wait.ForUnixContainer().UntilMessageIsLogged("SQL Server is now ready for client connections"))
                                                 .Build(), container => container.StartAsync());
    }

    /// <summary>The first of at most <see cref="Attempts"/> fresh containers that does not exit while it starts.</summary>
    public static async Task<TContainer> FirstThatStartsAsync<TContainer>(string image, Func<TContainer> create, Func<TContainer, Task> start)
        where TContainer : IAsyncDisposable
    {
        for (var attempt = 1; ; attempt++)
        {
            var container = create();
            try
            {
                await start(container);
                return container;
            }
            catch (ContainerNotRunningException crash)
            {
                await container.DisposeAsync();
                if (attempt == Attempts)
                    throw new InvalidOperationException($"{image} exited while it started, {Attempts} containers in a row. The last one's output follows.", crash);
            }
            catch
            {
                await container.DisposeAsync();
                throw;
            }
        }
    }
}
