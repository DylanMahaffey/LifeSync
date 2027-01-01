using LifeSync.Tests;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Workouts.Data;

namespace Workouts.Tests;

public class WorkoutsFactory() : DatabaseAppFactory<AppMarker>("Workouts")
{
    protected override Task SavePersonAsync(IServiceProvider services, Guid id, string username) =>
        services.GetRequiredService<WorkoutsDbContext>().SavePersonAsync(id, username, CancellationToken.None);

    /// <summary>Waits until this many requests are held up by what another one has locked.</summary>
    public async Task WaitForLocksAsync(int requests)
    {
        using var scope = Services.CreateScope(); // Its own connection, because a transaction keeps seeing the same activity.
        var db = scope.ServiceProvider.GetRequiredService<WorkoutsDbContext>();
        for (var tries = 0; tries < 100; tries++)
        {
            var waiting = await db.Database.SqlQuery<int>($"""
                SELECT count(*)::int AS "Value" FROM pg_stat_activity
                WHERE datname = current_database() AND wait_event_type = 'Lock'
                """).SingleAsync(TestContext.Current.CancellationToken);
            if (waiting == requests)
            {
                return;
            }

            await Task.Delay(50, TestContext.Current.CancellationToken);
        }

        Assert.Fail($"There were never {requests} requests waiting.");
    }
}
