using System.Net;
using System.Net.Http.Json;

namespace Workouts.Tests;

public class ProgressTests(WorkoutsFactory app) : IClassFixture<WorkoutsFactory>
{
    private const string Address = "/api/progress";

    private static readonly DateOnly Today = new(2026, 12, 28);

    private static TargetNumbers Reps(int reps, decimal? weight = null, bool inKilograms = false) =>
        new(reps, null, null, weight, inKilograms);

    private static TargetNumbers Time(int seconds, decimal? weight = null) => new(null, null, seconds, weight, false);

    private static LoggedMovementInput Did(string name, params TargetNumbers[] sets) => new(name, new(null, []), sets);

    private static async Task<Guid> LogAsync(HttpClient http, int daysAgo, bool isFinished, params LoggedMovementInput[] movements)
    {
        var workout = new NewWorkout(Guid.CreateVersion7(), new(Today.AddDays(-daysAgo), "Push A", isFinished, movements));
        (await http.PostAsJsonAsync("/api/workouts", workout, TestContext.Current.CancellationToken)).EnsureSuccessStatusCode();
        return workout.Id!.Value;
    }

    private static async Task<ProgressList> ListAsync(HttpClient http) =>
        (await http.GetFromJsonAsync<ProgressList>(Address, TestContext.Current.CancellationToken))!;

    private static async Task<ProgressDetails> GetAsync(HttpClient http, string name)
    {
        var id = (await ListAsync(http)).Movements.Single(movement => movement.Name == name).Id;
        return (await http.GetFromJsonAsync<ProgressDetails>($"{Address}/{id}", TestContext.Current.CancellationToken))!;
    }

    /// <summary>In each row, the first set is better than the second.</summary>
    public static TheoryData<TargetNumbers, TargetNumbers, bool> Ranked => new()
    {
        { Reps(3, 140), Reps(12, 135), false },
        { Reps(9, 135), Reps(8, 135), false },
        { Reps(1, 5), Reps(30), false },
        { Reps(12), Reps(10), false },
        { Time(90), Time(60), false },
        { Time(30, 25), Time(90, 10), false },
        { Reps(5, 100, true), Reps(5, 220), false }, // 220.5 lb.
        { Reps(5, 221), Reps(5, 100, true), true }, // 100.2 kg.
        { Reps(6, 100, true), Reps(5, 220.5m), false }, // They look the same in pounds, so the reps decide.
        { Reps(6, 220.5m), Reps(5, 100, true), true },
        { Reps(1, 62.55m, true), Reps(9, 62.5m, true), true }, // Nothing is rounded without another unit.
    };

    [Theory]
    [MemberData(nameof(Ranked))]
    public void The_heaviest_set_is_the_best_and_then_the_one_with_the_most_reps_or_time(TargetNumbers better, TargetNumbers worse, bool usesKilograms) =>
        Assert.True(BestSet.RankOf(better, usesKilograms).CompareTo(BestSet.RankOf(worse, usesKilograms)) > 0);

    [Fact]
    public async Task Every_movement_is_listed_with_its_last_time()
    {
        var http = app.SignedIn();
        var older = await LogAsync(http, 7, true, Did("Squat", Reps(5, 225)), Did("Dips", Reps(20, 50)));
        var newer = await LogAsync(http, 0, true, Did("Plank"), Did("Dips", Reps(10)), Did("Bench Press", Reps(8, 135), Reps(6, 140)), Did("Dips", Reps(12)));
        await LogAsync(http, 14, true, Did("Squat", Reps(1, 300))); // Logged later, but done earlier.
        await LogAsync(http, 0, false, Did("Curl", Reps(9))); // Not finished yet.

        var list = await ListAsync(http);
        Assert.False(list.UsesKilograms);
        Assert.Equal(
            [
                ("Dips", new TimeDone(newer, Today, Reps(12))), // Twice in one workout, and first in it.
                ("Bench Press", new(newer, Today, Reps(6, 140))),
                ("Squat", new(older, Today.AddDays(-7), Reps(5, 225))),
            ],
            list.Movements.Select(movement => (movement.Name, movement.Last)));
    }

    [Fact]
    public async Task A_movement_has_the_best_set_of_each_time()
    {
        var http = app.SignedIn();
        var first = await LogAsync(http, 21, true, Did("Dips", Reps(8, 25)));
        var best = await LogAsync(http, 14, true, Did("Dips", Reps(10), Reps(5, 45)));
        await LogAsync(http, 10, true, Did("Dips"), Did("Squat", Reps(5))); // Skipped.
        var morning = await LogAsync(http, 0, true, Did("Dips", Reps(5, 45)), Did("Dips", Reps(9, 40)));
        var evening = await LogAsync(http, 0, true, Did("Dips", Reps(3)));
        await LogAsync(http, 0, false, Did("Dips", Reps(99, 99))); // Not finished yet.

        var dips = await GetAsync(http, "Dips");
        Assert.Equal(
            [
                new(evening, Today, Reps(3)),
                new(morning, Today, Reps(5, 45)),
                new(best, Today.AddDays(-14), Reps(5, 45)),
                new(first, Today.AddDays(-21), Reps(8, 25)),
            ],
            dips.Times);
        Assert.Equal(dips.Times[2], dips.Best); // The first time that it was reached.
    }

    [Fact]
    public async Task Someone_without_workouts_has_no_progress() => Assert.Empty((await ListAsync(app.SignedIn())).Movements);

    [Fact]
    public async Task People_only_reach_their_own_progress()
    {
        var (ada, grace) = (app.SignedIn(), app.SignedIn());
        await LogAsync(ada, 0, true, Did("Dips", Reps(8)));
        await LogAsync(grace, 0, true, Did("Dips", Reps(4)));
        var id = (await GetAsync(ada, "Dips")).Id;

        Assert.Equal(Reps(4), Assert.Single((await GetAsync(grace, "Dips")).Times).Set);
        Assert.Equal(HttpStatusCode.NotFound, (await grace.GetAsync($"{Address}/{id}", TestContext.Current.CancellationToken)).StatusCode);
        foreach (var address in new[] { Address, $"{Address}/{id}" })
        {
            Assert.False((await app.SignedOut().GetAsync(address, TestContext.Current.CancellationToken)).IsSuccessStatusCode);
        }
    }

    [Fact]
    public async Task A_movement_without_a_finished_set_is_not_found()
    {
        var http = app.SignedIn();
        var workout = await LogAsync(http, 0, true, Did("Dips", Reps(8)));
        var id = (await GetAsync(http, "Dips")).Id;
        await http.DeleteAsync($"/api/workouts/{workout}", TestContext.Current.CancellationToken);
        await LogAsync(http, 0, true, Did("Dips"), Did("Squat", Reps(5))); // Skipped.
        await LogAsync(http, 0, false, Did("Dips", Reps(9))); // Not finished yet.

        Assert.Equal(HttpStatusCode.NotFound, (await http.GetAsync($"{Address}/{id}", TestContext.Current.CancellationToken)).StatusCode);
    }
}
