using LifeSync.Tests;
using Microsoft.Extensions.DependencyInjection;
using Workouts.Data;

namespace Workouts.Tests;

public class WorkoutsFactory() : AppFactory<AppMarker>("Workouts")
{
    protected override Task SavePersonAsync(IServiceProvider services, Guid id, string username) =>
        services.GetRequiredService<WorkoutsDbContext>().SavePersonAsync(id, username, CancellationToken.None);
}
