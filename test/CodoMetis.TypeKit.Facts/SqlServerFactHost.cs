using System.Runtime.CompilerServices;
using CodoMetis.TypeKit.EntityFrameworkCore.Tests;
using DotNet.Testcontainers.Containers;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace CodoMetis.TypeKit.Facts;

/// <summary>
/// A SQL Server database of its own for a fact, with plain EF Core and nothing of TypeKit's, in one container started
/// by the first fact that needs it: SQL Server 2022's Linux image, which CI's Linux leg runs and the entries pin, or the
/// image <c>TYPEKIT_MSSQL_IMAGE</c> names (the native arm64 <c>mcr.microsoft.com/azure-sql-edge</c>, on a machine that
/// would emulate 2022 under QEMU, where it does not start).
/// </summary>
/// <remarks>The facts that need it carry the trait <c>Needs=Docker</c>, which CI's Windows and macOS legs leave out.</remarks>
internal static class SqlServer
{
    private static readonly Lazy<Task<IContainer>> Container = new(() => SqlServerStart.StartAsync("TYPEKIT_MSSQL_IMAGE", "mcr.microsoft.com/mssql/server:2022-latest"));

    /// <summary>SQL Server 2025, for the facts of compatibility level 170, or the image <c>TYPEKIT_MSSQL2025_IMAGE</c> names.</summary>
    private static readonly Lazy<Task<IContainer>> Container2025 = new(() => SqlServerStart.StartAsync("TYPEKIT_MSSQL2025_IMAGE", "mcr.microsoft.com/mssql/server:2025-latest"));

    /// <summary>A fresh database for <paramref name="model"/>, created, and dropped when disposed; the model is cached per fact and test.</summary>
    public static async Task<SqlServerDb> ContextAsync(Action<ModelBuilder> model, Action<SqlServerDbContextOptionsBuilder>? sql = null, bool sqlServer2025 = false,
                                                       [CallerFilePath] string fact = "", [CallerMemberName] string test = "")
    {
        var container = await (sqlServer2025 ? Container2025 : Container).Value;
        var connection = new SqlConnectionStringBuilder
        {
            DataSource = $"{container.Hostname},{container.GetMappedPublicPort(1433)}",
            UserID = "sa",
            Password = SqlServerStart.Password,
            InitialCatalog = $"kb_{Guid.NewGuid():N}",
            TrustServerCertificate = true,
        }.ConnectionString;
        var options = new DbContextOptionsBuilder<SqlServerDb>().UseSqlServer(connection, sql)
                                                                 .ReplaceService<IModelCacheKeyFactory, SqlServerDb.CacheKey>()
                                                                 .Options;
        var db = new SqlServerDb(options, model, $"{Path.GetFileNameWithoutExtension(fact)}.{test}");

        // The server logs that it is ready before its login works, the first time it starts.
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await db.Database.EnsureCreatedAsync(TestContext.Current.CancellationToken);
                return db;
            }
            catch (SqlException) when (attempt < 60)
            {
                await Task.Delay(TimeSpan.FromSeconds(1), TestContext.Current.CancellationToken);
            }
        }
    }
}

/// <summary>A context whose model is the fact's, cached per fact.</summary>
internal sealed class SqlServerDb(DbContextOptions<SqlServerDb> options, Action<ModelBuilder> model, string fact) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder) => model(modelBuilder);

    public override async ValueTask DisposeAsync()
    {
        await Database.EnsureDeletedAsync();
        await base.DisposeAsync();
    }

    public sealed class CacheKey : IModelCacheKeyFactory
    {
        public object Create(DbContext context, bool designTime) => context is SqlServerDb db ? (typeof(SqlServerDb), db.FactName, designTime) : (context.GetType(), designTime);
    }

    private string FactName => fact;
}
