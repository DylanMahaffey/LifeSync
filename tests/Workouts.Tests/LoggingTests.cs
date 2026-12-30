using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Workouts.Tests;

public class LoggingTests(WorkoutsFactory app) : IClassFixture<WorkoutsFactory>
{
    private const string Address = "/api/workouts";

    private static readonly MovementNumbers NoPlan = new(null, []);

    private static TargetNumbers Reps(int reps, decimal? weight = null) => new(reps, null, null, weight, false);

    private static LoggedMovementInput Did(string name, params TargetNumbers[] sets) => new(name, NoPlan, sets);

    private static WorkoutInput Open(params LoggedMovementInput[] movements) => new(new(2026, 12, 28), "Push A", false, movements);

    private static WorkoutInput Finished(params LoggedMovementInput[] movements) => Open(movements) with { IsFinished = true };

    private static Task<HttpResponseMessage> SendAsync(HttpClient http, Guid? id, WorkoutInput? workout) =>
        http.PostAsJsonAsync(Address, new NewWorkout(id, workout));

    private static async Task<SavedWorkout> AddAsync(HttpClient http, WorkoutInput workout, Guid? id = null)
    {
        var response = await SendAsync(http, id ?? Guid.CreateVersion7(), workout);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<SavedWorkout>())!;
    }

    private static Task<HttpResponseMessage> EditAsync(HttpClient http, SavedWorkout opened, WorkoutInput workout) =>
        http.PutAsJsonAsync($"{Address}/{opened.Id}", new { opened.UpdatedAtUtc, workout });

    /// <summary>Records with lists are only equal to themselves, so this compares what is in them.</summary>
    private static async Task HasAsync(HttpClient http, SavedWorkout saved, WorkoutInput expected)
    {
        var found = (await http.GetFromJsonAsync<WorkoutDetails>($"{Address}/{saved.Id}"))!;
        Assert.Equal(JsonSerializer.Serialize(expected), JsonSerializer.Serialize(found.Workout));
        Assert.Equal(saved.UpdatedAtUtc, found.UpdatedAtUtc);
    }

    private static async Task<List<WorkoutSummary>> ListAsync(HttpClient http) =>
        (await http.GetFromJsonAsync<List<WorkoutSummary>>(Address))!;

    [Fact]
    public async Task A_workout_is_logged_set_by_set()
    {
        var http = app.SignedIn();
        var plan = new MovementNumbers(3, [new(8, 12, null, 135, false)]);
        var workout = Open(new("Bench Press", plan, []), new("Plank", NoPlan, []), Did("Bench Press"));
        var saved = await AddAsync(http, workout);
        await HasAsync(http, saved, workout);

        foreach (var movements in new LoggedMovementInput[][]
        {
            [new("Bench Press", plan, [Reps(8, 135)]), new("Plank", NoPlan, []), Did("Bench Press")],
            [new("Bench Press", plan, [Reps(8, 135), Reps(7, 62.5m)]), new("Plank", NoPlan, [new(null, null, 90, 10, true)]), Did("Bench Press")],
        })
        {
            workout = Open(movements);
            saved = (await (await EditAsync(http, saved, workout)).Content.ReadFromJsonAsync<SavedWorkout>())!;
            await HasAsync(http, saved, workout);
        }

        var finished = await EditAsync(http, saved, workout with { IsFinished = true });
        Assert.Equal(HttpStatusCode.OK, finished.StatusCode);
        Assert.True(Assert.Single(await ListAsync(http)).IsFinished);
    }

    [Fact]
    public async Task Trying_again_after_a_lost_answer_does_not_log_a_set_twice()
    {
        var http = app.SignedIn();
        var opened = await AddAsync(http, Open(Did("Dips")));
        var workout = Open(Did("Dips", Reps(8, 62.50m)));
        var first = await EditAsync(http, opened, workout);
        var again = await EditAsync(http, opened, workout);

        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
        var saved = (await first.Content.ReadFromJsonAsync<SavedWorkout>())!;
        Assert.Equal(saved, await again.Content.ReadFromJsonAsync<SavedWorkout>());
        await HasAsync(http, saved, workout);
    }

    [Fact]
    public async Task Adding_a_finished_workout_again_replaces_it()
    {
        var http = app.SignedIn();
        var id = Guid.CreateVersion7();
        var workout = Finished(Did("Dips", Reps(8)));
        await AddAsync(http, workout, id);
        await HasAsync(http, await AddAsync(http, workout, id), workout);

        var corrected = Finished(Did("Squat", Reps(5)), Did("Dips", Reps(9))) with { Date = new(2026, 12, 27) };
        var saved = await AddAsync(http, corrected, id);
        Assert.Equal(id, saved.Id);
        await HasAsync(http, saved, corrected);
        Assert.Single(await ListAsync(http));

        Assert.Equal(HttpStatusCode.Conflict, (await SendAsync(http, id, Open(Did("Dips")))).StatusCode);
        await HasAsync(http, saved, corrected);
    }

    [Fact]
    public async Task Adding_the_same_workout_many_times_at_once_adds_it_once()
    {
        var http = app.SignedIn();
        var (id, workout) = (Guid.CreateVersion7(), Finished(Did("Dips", Reps(8))));
        var saved = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => AddAsync(http, workout, id)));
        await HasAsync(http, saved.MaxBy(one => one.UpdatedAtUtc)!, workout);
        Assert.Single(await ListAsync(http));
    }

    [Fact]
    public async Task A_new_workout_needs_a_version_7_id_that_is_not_from_the_future()
    {
        var http = app.SignedIn();
        var workout = Finished(Did("Dips", Reps(8)));
        var now = DateTimeOffset.UtcNow;
        var otherVariant = Guid.Parse($"{Guid.CreateVersion7().ToString()[..19]}7{Guid.NewGuid().ToString()[20..]}");
        foreach (var id in new Guid?[] { null, Guid.Empty, Guid.NewGuid(), otherVariant, Guid.CreateVersion7(now.AddDays(1).AddMinutes(5)) })
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(http, id, workout)).StatusCode);
        }

        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(http, Guid.CreateVersion7(), null)).StatusCode);
        Assert.Empty(await ListAsync(http));

        // The clock of the device can be off, and a form can stay open for a long time.
        await AddAsync(http, workout, Guid.CreateVersion7(now.AddDays(1).AddMinutes(-5)));
        await AddAsync(http, workout, Guid.CreateVersion7(now.AddYears(-1)));
        Assert.Equal(2, (await ListAsync(http)).Count);
    }

    [Fact]
    public async Task A_version_that_has_changed_since_is_not_replaced()
    {
        var http = app.SignedIn();
        var opened = await AddAsync(http, Open(Did("Dips")));
        var workout = Open(Did("Dips", Reps(8)));
        var saved = (await (await EditAsync(http, opened, workout)).Content.ReadFromJsonAsync<SavedWorkout>())!;

        Assert.Equal(HttpStatusCode.Conflict, (await EditAsync(http, opened, Open(Did("Dips", Reps(9))))).StatusCode);
        await HasAsync(http, saved, workout);
    }

    [Fact]
    public async Task Beginning_again_opens_the_workout_that_is_still_open()
    {
        var http = app.SignedIn();
        var open = await AddAsync(http, Open(Did("Dips")));
        Assert.Equal(open, await AddAsync(http, Open(Did("Squat"))));

        // A finished one can be added next to it, but can't be opened again.
        var finished = await AddAsync(http, Finished(Did("Squat", Reps(5))));
        Assert.NotEqual(open.Id, finished.Id);
        Assert.Equal(HttpStatusCode.Conflict, (await EditAsync(http, finished, Open(Did("Squat", Reps(5))))).StatusCode);
        Assert.Equal(2, (await ListAsync(http)).Count);

        await EditAsync(http, open, Finished(Did("Dips", Reps(8))));
        Assert.NotEqual(open.Id, (await AddAsync(http, Open(Did("Dips")))).Id);
    }

    [Fact]
    public async Task Many_begins_at_once_open_one_workout()
    {
        var http = app.SignedIn();
        var opened = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => AddAsync(http, Open(Did("Dips")))));
        Assert.Single(opened.Distinct());
        Assert.Single(await ListAsync(http));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Beginning_works_while_the_open_workout_is_finished_or_deleted(bool finishes)
    {
        var http = app.SignedIn();
        for (var round = 0; round < 30; round++)
        {
            var open = await AddAsync(http, Open(Did("Dips")));
            var close = finishes ? EditAsync(http, open, Finished(Did("Dips", Reps(8)))) : http.DeleteAsync($"{Address}/{open.Id}");
            await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => AddAsync(http, Open(Did("Squat")))));
            Assert.True((await close).IsSuccessStatusCode);
        }

        Assert.InRange((await ListAsync(http)).Count(workout => !workout.IsFinished), 0, 1);
    }

    [Fact]
    public async Task The_newest_day_comes_first()
    {
        var http = app.SignedIn();
        foreach (var day in new[] { 5, 20, 1 })
        {
            await AddAsync(http, Finished(Did("Dips", Reps(8))) with { Date = new(2026, 12, day) });
        }

        Assert.Equal([20, 5, 1], (await ListAsync(http)).Select(workout => workout.Date.Day));
    }

    [Fact]
    public async Task A_workout_can_begin_empty_and_get_its_movements_later()
    {
        var http = app.SignedIn();
        var saved = await AddAsync(http, Open());
        await HasAsync(http, saved, Open());

        Assert.Equal(HttpStatusCode.BadRequest, (await EditAsync(http, saved, Finished())).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await EditAsync(http, saved, Finished(Did("Dips", Reps(8))))).StatusCode);
    }

    [Fact]
    public async Task What_was_done_last_time_is_found_for_each_movement()
    {
        var (http, other) = (app.SignedIn(), app.SignedIn());
        var today = new DateOnly(2026, 12, 28);
        await AddAsync(http, Finished(Did("Dips", Reps(9)), Did("Squat", Reps(5, 225))) with { Date = today.AddDays(-7) });
        await AddAsync(http, Finished(Did("dips", Reps(10, 25), Reps(8, 25)), Did("Squat"), Did("Dips", Reps(20))) with { Date = today });
        await AddAsync(http, Finished(Did("Dips", Reps(1))) with { Date = today.AddDays(-14) }); // Logged later, but done earlier.
        await AddAsync(http, Open(Did("Dips", Reps(2)), Did("Plank", Reps(3)))); // Not finished yet.
        await AddAsync(other, Finished(Did("Dips", Reps(4))));

        var last = (await http.GetFromJsonAsync<List<LastTime>>($"{Address}/last"))!.OrderBy(time => time.Name, StringComparer.Ordinal);
        Assert.Equal(
            JsonSerializer.Serialize<LastTime[]>([new("Dips", today, [Reps(10, 25), Reps(8, 25)]), new("Squat", today.AddDays(-7), [Reps(5, 225)])]),
            JsonSerializer.Serialize(last));
    }

    [Fact]
    public async Task Changing_the_plan_leaves_logged_workouts_alone()
    {
        var http = app.SignedIn();
        var added = await http.PostAsJsonAsync("/api/days", new DayInput("Push A", ["Dips"]));
        var workout = Finished(Did("Dips", Reps(8)));
        var saved = await AddAsync(http, workout);

        Assert.Equal(HttpStatusCode.NoContent, (await http.DeleteAsync(added.Headers.Location)).StatusCode);
        await HasAsync(http, saved, workout);
    }

    [Fact]
    public async Task People_only_reach_their_own_workouts()
    {
        var (ada, grace) = (app.SignedIn(), app.SignedIn());
        var workout = Open(Did("Dips", Reps(8)));
        var saved = await AddAsync(ada, workout);

        Assert.Empty(await ListAsync(grace));
        Assert.Equal(HttpStatusCode.NotFound, (await grace.GetAsync($"{Address}/{saved.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await EditAsync(grace, saved, workout)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await grace.DeleteAsync($"{Address}/{saved.Id}")).StatusCode);
        Assert.NotEqual(saved.Id, (await AddAsync(grace, Open(Did("Dips")))).Id);
        Assert.Equal(HttpStatusCode.Conflict, (await SendAsync(grace, saved.Id, Finished(Did("Dips", Reps(9))))).StatusCode);
        Assert.Single(await ListAsync(grace));
        await HasAsync(ada, saved, workout);
    }

    [Fact]
    public async Task A_deleted_workout_is_gone()
    {
        var http = app.SignedIn();
        var saved = await AddAsync(http, Open(Did("Dips", Reps(8))));

        Assert.Equal(HttpStatusCode.NoContent, (await http.DeleteAsync($"{Address}/{saved.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await http.DeleteAsync($"{Address}/{saved.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await EditAsync(http, saved, Open(Did("Dips")))).StatusCode);
        Assert.Empty(await ListAsync(http));
    }

    [Fact]
    public async Task Someone_who_is_not_signed_in_reaches_nothing()
    {
        var http = app.SignedOut();
        var workout = Open(Did("Dips"));
        HttpResponseMessage[] responses =
        [
            await http.GetAsync(Address),
            await http.GetAsync($"{Address}/last"),
            await http.GetAsync($"{Address}/{Guid.CreateVersion7()}"),
            await SendAsync(http, Guid.CreateVersion7(), workout),
            await EditAsync(http, new(Guid.CreateVersion7(), DateTime.UtcNow), workout),
            await http.DeleteAsync($"{Address}/{Guid.CreateVersion7()}"),
        ];
        Assert.All(responses, response => Assert.False(response.IsSuccessStatusCode));
    }

    public static TheoryData<WorkoutInput> Refused =>
    [
        Open(Did("Dips")) with { Date = null },
        Open(Did("Dips")) with { Date = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(2) },
        Open(Did("Dips")) with { Date = new(1999, 12, 31) },
        Open(Did("Dips")) with { Title = " " },
        Open(Did("Dips")) with { IsFinished = null },
        Finished(),
        Open([null!]),
        Open(Did(" ")),
        Open(new LoggedMovementInput("Dips", null, [])),
        Open(new LoggedMovementInput("Dips", new(0, []), [])),
        Open(new LoggedMovementInput("Dips", NoPlan, null)),
        Open(Did("Dips", [null!])),
        Open(Did("Dips", new TargetNumbers(null, null, null, 135, false))),
        Open(Did("Dips", new TargetNumbers(8, 12, null, 135, false))),
        Open(Did("Dips", new TargetNumbers(8, null, 30, null, false))),
        Open(Did("Dips", Reps(0))),
        Open(Did("Dips", new TargetNumbers(8, null, null, 135.125m, false))),
        Open(Did("Dips", [.. Enumerable.Repeat(Reps(8), 51)])),
        Finished(Did("Dips"), Did("Squat")),
    ];

    [Theory]
    [MemberData(nameof(Refused))]
    public async Task Workouts_that_make_no_sense_are_refused(WorkoutInput workout)
    {
        var http = app.SignedIn();
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(http, Guid.CreateVersion7(), workout)).StatusCode);
        Assert.Empty(await ListAsync(http));
    }

    [Fact]
    public async Task The_largest_workout_that_the_rules_allow_is_saved()
    {
        var http = app.SignedIn();
        var set = new TargetNumbers(1000, null, null, 9998.99m, false);
        var plan = new MovementNumbers(50, [.. Enumerable.Repeat(new TargetNumbers(999, 1000, null, 9999, false), 50)]);
        var movement = new LoggedMovementInput(new string('a', 100), plan, [.. Enumerable.Repeat(set, 50)]);
        var workout = Finished([.. Enumerable.Repeat(movement, 100)]) with { Date = new(2000, 1, 1) };
        await HasAsync(http, await AddAsync(http, workout), workout);
    }

    [Theory]
    [InlineData("/workouts")]
    [InlineData("/workouts/new")]
    [InlineData("/workouts/begin")]
    [InlineData("/workouts/1")]
    [InlineData("/workouts/1/log")]
    [InlineData("/workouts/1/edit")]
    [InlineData("/workouts/1/delete")]
    public async Task The_pages_have_an_address(string address) =>
        Assert.Equal(HttpStatusCode.OK, (await app.SignedOut().GetAsync(address)).StatusCode);
}
