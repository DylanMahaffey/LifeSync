using LoginServer.Tests;
using Microsoft.AspNetCore.Hosting;

namespace LifeSync.Tests;

/// <summary>Runs a real app in memory with its own empty database, and without a login server.</summary>
/// <typeparam name="T">A class in the app.</typeparam>
/// <param name="connectionName">What the app's settings call the connection to its database.</param>
public abstract class DatabaseAppFactory<T>(string connectionName) : AppFactory<T>
    where T : class
{
    public string ConnectionString { get; } = TestDatabase.NewConnectionString();

    protected abstract override Task SavePersonAsync(IServiceProvider services, Guid id, string username);

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseSetting($"ConnectionStrings:{connectionName}", ConnectionString);
    }
}
