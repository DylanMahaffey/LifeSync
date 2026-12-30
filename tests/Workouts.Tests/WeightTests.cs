using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Workouts.Data;

namespace Workouts.Tests;

public class WeightTests(WorkoutsFactory app) : IClassFixture<WorkoutsFactory>
{
    private const string Address = "/api/weights";
    private static readonly DateOnly Today = DateOnly.FromDateTime(DateTime.UtcNow);

    private static Task<HttpResponseMessage> SaveAsync(
        HttpClient http, DateOnly? date, decimal? weight, bool? inKilograms = false, int? agreedTo = null) =>
        http.PutAsJsonAsync(Address, new { date, weight, inKilograms, agreedTo });

    private static async Task<WeightState> GetAsync(HttpClient http, string query = "") =>
        (await http.GetFromJsonAsync<WeightState>(Address + query, TestContext.Current.CancellationToken))!;

    [Fact]
    public async Task Weights_are_saved_replaced_and_deleted()
    {
        var http = app.SignedIn();
        var state = await GetAsync(http);
        Assert.Equal((false, false), (state.IsTracked, state.InKilograms));
        Assert.Empty(state.Weights);

        (await SaveAsync(http, Today.AddDays(-9), 180, agreedTo: 2)).EnsureSuccessStatusCode();
        (await SaveAsync(http, Today, 176.4m)).EnsureSuccessStatusCode(); // Agreeing once is enough.
        (await SaveAsync(http, Today, 80.25m, true)).EnsureSuccessStatusCode();
        state = await GetAsync(http);
        Assert.Equal((true, true), (state.IsTracked, state.InKilograms)); // The unit of the newest one.
        Assert.Equal([new(Today, 80.25m, true), new(Today.AddDays(-9), 180, false)], state.Weights);

        state = await GetAsync(http, $"?from={Today.AddDays(-8):yyyy-MM-dd}");
        Assert.Equal([new(Today, 80.25m, true)], state.Weights);

        Assert.Equal(HttpStatusCode.NoContent, (await http.DeleteAsync($"{Address}/{Today:yyyy-MM-dd}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await http.DeleteAsync($"{Address}/{Today:yyyy-MM-dd}")).StatusCode);
        state = await GetAsync(http, $"?from={Today:yyyy-MM-dd}");
        Assert.Equal((true, false), (state.IsTracked, state.InKilograms)); // Also when that one isn't in the answer.
        Assert.Empty(state.Weights);
        Assert.Single((await GetAsync(http)).Weights);

        Assert.Equal(HttpStatusCode.NoContent, (await http.DeleteAsync(Address)).StatusCode);
        state = await GetAsync(http);
        Assert.False(state.IsTracked);
        Assert.Empty(state.Weights);
    }

    [Fact]
    public async Task Nothing_is_stored_without_an_agreement()
    {
        var http = app.SignedIn();
        Assert.Equal(HttpStatusCode.BadRequest, (await SaveAsync(http, Today, 180)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await SaveAsync(http, Today, 180, agreedTo: 1)).StatusCode); // An older text.
        Assert.False((await GetAsync(http)).IsTracked);

        // A page that was left open can't start again after everything was deleted.
        (await SaveAsync(http, Today, 180, agreedTo: 2)).EnsureSuccessStatusCode();
        (await http.DeleteAsync(Address)).EnsureSuccessStatusCode();
        var refused = await SaveAsync(http, Today, 180);
        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        Assert.Contains("Reload the page to start again.", await refused.Content.ReadAsStringAsync(TestContext.Current.CancellationToken), StringComparison.Ordinal);
        Assert.Empty((await GetAsync(http)).Weights);
    }

    [Fact]
    public async Task The_first_agreement_is_remembered()
    {
        var http = app.SignedIn();
        (await SaveAsync(http, Today, 187.65m, agreedTo: 2)).EnsureSuccessStatusCode();
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<WorkoutsDbContext>();
        var id = (await db.BodyWeights.AsNoTracking().SingleAsync(weight => weight.Weight == 187.65m, TestContext.Current.CancellationToken)).OwnerId;
        var people = db.People.AsNoTracking().Where(person => person.Id == id);
        var person = await people.SingleAsync(TestContext.Current.CancellationToken);
        Assert.Equal(2, person.WeightAgreedTo);
        Assert.InRange(person.WeightAgreedAtUtc!.Value, DateTime.UtcNow.AddMinutes(-1), DateTime.UtcNow);

        (await SaveAsync(http, Today, 181, agreedTo: 2)).EnsureSuccessStatusCode();
        Assert.Equal(person.WeightAgreedAtUtc, (await people.SingleAsync(TestContext.Current.CancellationToken)).WeightAgreedAtUtc);

        (await http.DeleteAsync(Address)).EnsureSuccessStatusCode();
        person = await people.SingleAsync(TestContext.Current.CancellationToken);
        Assert.Equal((null, null), (person.WeightAgreedTo, person.WeightAgreedAtUtc));
    }

    [Fact]
    public async Task Wrong_weights_are_refused()
    {
        var http = app.SignedIn();
        (await SaveAsync(http, new(2000, 1, 1), 25, true, 2)).EnsureSuccessStatusCode();
        foreach (var (date, weight, inKilograms) in new (DateOnly?, decimal?, bool?)[]
        {
            (null, 180, false), (Today.AddDays(3), 180, false), (Today, null, false), (Today, 180, null),
            (Today, 55.11m, false), (Today, 881.85m, false), (Today, 24.99m, true), (Today, 400.01m, true),
            (new(1999, 12, 31), 180, false), (DateOnly.MinValue, 180, false), (Today, 180.125m, false),
        })
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await SaveAsync(http, date, weight, inKilograms)).StatusCode);
        }

        Assert.Single((await GetAsync(http)).Weights);
    }

    [Fact]
    public async Task Saving_a_day_twice_at_once_gives_one_weight()
    {
        var http = app.SignedIn();
        var answers = await Task.WhenAll(Enumerable.Range(0, 5).Select(more => SaveAsync(http, Today, 180 + more, agreedTo: 2)));
        Assert.All(answers, answer => Assert.Equal(HttpStatusCode.OK, answer.StatusCode));
        Assert.Single((await GetAsync(http)).Weights);
    }

    [Fact]
    public async Task Deleting_a_day_waits_for_a_save()
    {
        var http = app.SignedIn();
        (await SaveAsync(http, Today, 192.35m, agreedTo: 2)).EnsureSuccessStatusCode();
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<WorkoutsDbContext>();
        var id = (await db.BodyWeights.AsNoTracking().SingleAsync(weight => weight.Weight == 192.35m, TestContext.Current.CancellationToken)).OwnerId;

        // Locks the person, like a save that isn't done yet.
        await using var save = await db.Database.BeginTransactionAsync(TestContext.Current.CancellationToken);
        await db.LockPersonAsync(id, TestContext.Current.CancellationToken);
        var delete = http.DeleteAsync($"{Address}/{Today:yyyy-MM-dd}");
        await Task.WhenAny(delete, Task.Delay(500, TestContext.Current.CancellationToken));
        Assert.False(delete.IsCompleted);

        await save.CommitAsync(TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.NoContent, (await delete).StatusCode);
    }

    [Fact]
    public async Task People_only_reach_their_own()
    {
        var ada = app.SignedIn();
        (await SaveAsync(ada, Today, 180, agreedTo: 2)).EnsureSuccessStatusCode();
        var grace = app.SignedIn();
        Assert.Empty((await GetAsync(grace)).Weights);
        Assert.Equal(HttpStatusCode.NotFound, (await grace.DeleteAsync($"{Address}/{Today:yyyy-MM-dd}")).StatusCode);
        (await SaveAsync(grace, Today, 150, agreedTo: 2)).EnsureSuccessStatusCode();
        (await grace.DeleteAsync(Address)).EnsureSuccessStatusCode();
        Assert.Equal(180, Assert.Single((await GetAsync(ada)).Weights).Weight);

        var nobody = app.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await nobody.GetAsync(Address, TestContext.Current.CancellationToken)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await SaveAsync(nobody, Today, 180, agreedTo: 2)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await nobody.DeleteAsync(Address)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await nobody.DeleteAsync($"{Address}/{Today:yyyy-MM-dd}")).StatusCode);
    }
}
