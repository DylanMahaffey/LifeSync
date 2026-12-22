using OpenIddict.Abstractions;

namespace LoginServer.OpenId;

/// <summary>Deletes old tokens so the database doesn't grow forever.</summary>
public class ExpiredTokenCleanup(IServiceScopeFactory scopes, ILogger<ExpiredTokenCleanup> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromHours(1));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await PruneAsync(scopes, stoppingToken);
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError(exception, "Could not clean up expired tokens");
            }
        }
    }

    public static async Task PruneAsync(IServiceScopeFactory scopes, CancellationToken cancellationToken)
    {
        // Recent entries are kept so that reuse of a stolen token can still be detected.
        var threshold = DateTimeOffset.UtcNow.AddDays(-14);
        await using var scope = scopes.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IOpenIddictTokenManager>()
            .PruneAsync(threshold, cancellationToken);
        await scope.ServiceProvider.GetRequiredService<IOpenIddictAuthorizationManager>()
            .PruneAsync(threshold, cancellationToken);
    }
}
