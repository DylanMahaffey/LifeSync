using LifeSync.Tests;
using Microsoft.Extensions.DependencyInjection;
using Recipes.Data;

namespace Recipes.Tests;

public class RecipesFactory() : DatabaseAppFactory<AppMarker>("Recipes")
{
    protected override Task SavePersonAsync(IServiceProvider services, Guid id, string username) =>
        services.GetRequiredService<RecipesDbContext>().SavePersonAsync(id, username, CancellationToken.None);
}
