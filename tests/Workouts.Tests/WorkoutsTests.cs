using LifeSync.Tests;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Workouts.Data;

namespace Workouts.Tests;

public class WorkoutsTests(WorkoutsFactory app)
    : StartTests<AppMarker>(app, "LifeSync Workouts"), IClassFixture<WorkoutsFactory>
{
    [Fact]
    public async Task Someone_who_signs_in_again_is_saved_once_with_their_newest_username()
    {
        var id = Guid.CreateVersion7();
        await using var scope = App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<WorkoutsDbContext>();
        await db.SavePersonAsync(id, "grace", CancellationToken.None);
        await db.SavePersonAsync(id, "grace-hopper", CancellationToken.None);

        var person = await db.People.SingleAsync(p => p.Id == id);
        Assert.Equal("grace-hopper", person.Username);
    }
}
