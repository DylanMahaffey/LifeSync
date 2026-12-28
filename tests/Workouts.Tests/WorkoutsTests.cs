using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Workouts.Data;

namespace Workouts.Tests;

public class WorkoutsTests(WorkoutsFactory app) : IClassFixture<WorkoutsFactory>
{
    [Fact]
    public async Task Everyone_gets_the_app_at_its_start_page()
    {
        var response = await app.SignedOut().GetAsync("/");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("<title>LifeSync Workouts</title>", await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("/no-such-page")]
    [InlineData("/api/no-such-address")]
    public async Task Addresses_that_do_not_exist_are_not_found(string address) =>
        Assert.Equal(HttpStatusCode.NotFound, (await app.SignedIn().GetAsync(address)).StatusCode);

    [Fact]
    public async Task The_app_knows_who_is_signed_in()
    {
        Assert.Null(await UsernameAsync(app.SignedOut()));
        Assert.StartsWith("ada-", await UsernameAsync(app.SignedIn()), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Someone_who_signs_in_again_is_saved_once_with_their_newest_username()
    {
        var id = Guid.CreateVersion7();
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<WorkoutsDbContext>();
        await db.SavePersonAsync(id, "grace", CancellationToken.None);
        await db.SavePersonAsync(id, "grace-hopper", CancellationToken.None);

        var person = await db.People.SingleAsync(p => p.Id == id);
        Assert.Equal("grace-hopper", person.Username);
    }

    private static async Task<string?> UsernameAsync(HttpClient http) =>
        (await http.GetFromJsonAsync<JsonObject>("/api/me"))!["username"]?.GetValue<string>();
}
