using Npgsql;
using Testcontainers.PostgreSql;

namespace LoginServer.Tests;

/// <summary>
/// One throwaway PostgreSQL container per test run, shared because starting it is slow.
/// Each server gets its own database inside it. Testcontainers removes the container afterwards.
/// </summary>
public static class TestDatabase
{
    private static readonly Lazy<Task<PostgreSqlContainer>> Container = new(() => Task.Run(async () =>
    {
        // Keep the version the same as compose.yaml. Test data is disposable, so skip waiting for the disk.
        var container = new PostgreSqlBuilder("postgres:18").WithCommand("-c", "fsync=off").Build();
        await container.StartAsync();
        return container;
    }));

    /// <summary>A connection string for a new database, which the server creates when it applies migrations.</summary>
    public static string NewConnectionString() =>
        new NpgsqlConnectionStringBuilder(Container.Value.GetAwaiter().GetResult().GetConnectionString())
        {
            Database = $"test_{Guid.NewGuid():N}",
            MaxPoolSize = 20,
        }.ConnectionString;
}
