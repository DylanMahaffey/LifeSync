using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;

namespace Workouts.Tests;

public class NumbersTests(WorkoutsFactory app) : IClassFixture<WorkoutsFactory>
{
    private static readonly MovementNumbers None = new(null, []);

    private static MovementNumbers Same(int? sets, int? reps = null, decimal? weight = null) =>
        new(sets, [new(reps, null, null, weight, false)]);

    private static JsonObject Template(params string[] movements) =>
        new() { ["title"] = "Push", ["movements"] = new JsonArray([.. movements.Select(name => (JsonNode)name)]) };

    /// <summary>Makes a day template, puts it on these days, and returns it.</summary>
    private static async Task<DayDetails> PlanAsync(HttpClient http, int[] weekdays, params string[] movements)
    {
        var added = await http.PostAsJsonAsync("/api/days", Template(movements));
        var day = (await http.GetFromJsonAsync<DayDetails>(added.Headers.Location))!;
        foreach (var weekday in weekdays)
        {
            await ChooseAsync(http, weekday, day.Id);
        }

        return day;
    }

    private static async Task ChooseAsync(HttpClient http, int weekday, Guid dayId) =>
        (await http.PutAsJsonAsync(await http.DayAddressAsync(weekday), new { dayId })).EnsureSuccessStatusCode();

    private static async Task<HttpStatusCode> SaveAsync(
        HttpClient http, int weekday, DayDetails day, bool usesKilograms, params MovementNumbers?[] movements) =>
        await SaveAtAsync(http, await http.DayAddressAsync(weekday), day, usesKilograms, movements);

    private static async Task<HttpStatusCode> SaveAtAsync(
        HttpClient http, string address, DayDetails day, bool usesKilograms, params MovementNumbers?[] movements) =>
        (await http.PutAsJsonAsync($"{address}/numbers",
            new { dayUpdatedAtUtc = day.UpdatedAtUtc, usesKilograms, movements })).StatusCode;

    /// <summary>The numbers of one day. Records with lists are only equal to themselves, so this compares what is in them.</summary>
    private static async Task HasAsync(HttpClient http, int weekday, params MovementNumbers[] expected) =>
        Assert.Equivalent(expected, (await http.GetProgramAsync()).Weeks[0].Days.Single(day => day.Weekday == weekday).Numbers, strict: true);

    [Fact]
    public async Task Numbers_come_back_as_they_were_saved()
    {
        var http = app.SignedIn();
        var day = await PlanAsync(http, [1], "Bench Press", "Plank", "Dips", "Flyes");
        await HasAsync(http, 1, None, None, None, None);

        MovementNumbers[] numbers =
        [
            new(3, [new(8, 12, null, 135, false), new(6, null, null, 62.25m, true), new(null, null, null, null, false)]),
            new(2, [new(null, null, 90, null, false)]),
            None,
            new(4, []),
        ];
        Assert.Equal(HttpStatusCode.OK, await SaveAsync(http, 1, day, true, numbers));
        await HasAsync(http, 1, numbers);
        Assert.True((await http.GetProgramAsync()).UsesKilograms);

        Assert.Equal(HttpStatusCode.OK, await SaveAsync(http, 1, day, false, None, None, None, Same(5, 5)));
        await HasAsync(http, 1, None, None, None, Same(5, 5));
        Assert.False((await http.GetProgramAsync()).UsesKilograms);
    }

    [Fact]
    public async Task The_same_template_has_its_own_numbers_on_each_day()
    {
        var http = app.SignedIn();
        var day = await PlanAsync(http, [1, 5], "Dips");
        await SaveAsync(http, 1, day, false, Same(3, 8));
        await SaveAsync(http, 5, day, false, Same(5, 5));

        await HasAsync(http, 1, Same(3, 8));
        await HasAsync(http, 5, Same(5, 5));
    }

    [Fact]
    public async Task The_same_movement_twice_in_a_day_has_its_own_numbers_each_time()
    {
        var http = app.SignedIn();
        var day = await PlanAsync(http, [1], "Dips", "Plank", "dips");
        Assert.Equal(HttpStatusCode.OK, await SaveAsync(http, 1, day, false, Same(3, 8), None, Same(1, 20)));

        await HasAsync(http, 1, Same(3, 8), None, Same(1, 20));
    }

    [Fact]
    public async Task Numbers_are_still_there_after_a_rest_day_or_another_template()
    {
        var http = app.SignedIn();
        var push = await PlanAsync(http, [1], "Dips");
        await SaveAsync(http, 1, push, false, Same(3, 8));

        await PlanAsync(http, [1], "Dips"); // Another template with the same movement.
        await HasAsync(http, 1, None);
        await http.DeleteAsync(await http.DayAddressAsync(1));
        await ChooseAsync(http, 1, push.Id);
        await HasAsync(http, 1, Same(3, 8));
    }

    [Fact]
    public async Task Movements_keep_their_numbers_when_the_template_is_edited()
    {
        var http = app.SignedIn();
        var opened = await PlanAsync(http, [1], "Bench Press", "Dips", "Flyes");
        await SaveAsync(http, 1, opened, false, Same(3, 8), Same(4, 10), Same(2, 15));

        var edit = new JsonObject { ["updatedAtUtc"] = opened.UpdatedAtUtc, ["day"] = Template("Flyes", "Plank", "bench press") };
        Assert.Equal(HttpStatusCode.OK, (await http.PutAsJsonAsync($"/api/days/{opened.Id}", edit)).StatusCode);
        await HasAsync(http, 1, Same(2, 15), None, Same(3, 8));

        // The page was opened before the edit, so these would end up at other movements.
        Assert.Equal(HttpStatusCode.Conflict, await SaveAsync(http, 1, opened, false, None, None, None));
        await HasAsync(http, 1, Same(2, 15), None, Same(3, 8));
    }

    [Fact]
    public async Task Numbers_are_refused_for_a_rest_day_another_template_or_another_number_of_movements()
    {
        var http = app.SignedIn();
        var push = await PlanAsync(http, [1], "Dips");
        Assert.Equal(HttpStatusCode.Conflict, await SaveAsync(http, 2, push, false, Same(3)));
        Assert.Equal(HttpStatusCode.Conflict, await SaveAsync(http, 1, push, false, Same(3), Same(3)));

        await PlanAsync(http, [1], "Dips");
        Assert.Equal(HttpStatusCode.Conflict, await SaveAsync(http, 1, push, false, Same(3)));
        await HasAsync(http, 1, None);
    }

    [Fact]
    public async Task Deleting_a_template_deletes_its_numbers()
    {
        var http = app.SignedIn();
        var day = await PlanAsync(http, [1], "Dips");
        await SaveAsync(http, 1, day, false, Same(3, 8));

        Assert.Equal(HttpStatusCode.NoContent, (await http.DeleteAsync($"/api/days/{day.Id}")).StatusCode);
        Assert.Empty((await http.GetProgramAsync()).Weeks[0].Days);
    }

    [Fact]
    public async Task People_only_reach_their_own_numbers_and_unit()
    {
        var (ada, grace) = (app.SignedIn(), app.SignedIn());
        var day = await PlanAsync(ada, [1], "Dips");
        await SaveAsync(ada, 1, day, true, Same(3, 8));

        Assert.Equal(HttpStatusCode.Conflict, await SaveAsync(grace, 1, day, false, Same(1, 1)));
        await PlanAsync(grace, [1], "Dips");
        await HasAsync(grace, 1, None);
        Assert.False((await grace.GetProgramAsync()).UsesKilograms);
        await HasAsync(ada, 1, Same(3, 8));
        var monday = await ada.DayAddressAsync(1);
        Assert.Equal(HttpStatusCode.Conflict, await SaveAtAsync(grace, monday, day, false, Same(1)));
        Assert.NotEqual(HttpStatusCode.OK, await SaveAtAsync(app.SignedOut(), monday, day, false, Same(1)));
        await HasAsync(ada, 1, Same(3, 8));
    }

    public static TheoryData<MovementNumbers?> Refused =>
    [
        (MovementNumbers?)null,
        new MovementNumbers(0, []),
        new MovementNumbers(51, []),
        new MovementNumbers(3, null),
        new MovementNumbers(3, [null!]),
        new MovementNumbers(3, [new(8, null, null, null, false), new(8, null, null, null, false)]),
        new MovementNumbers(null, [new(8, null, null, null, false), new(8, null, null, null, false)]),
        Same(3, 0),
        Same(3, 1001),
        Same(3, 8, 0),
        Same(3, 8, 10_000),
        Same(3, 8, 62.125m),
        new MovementNumbers(3, [new(null, null, 0, null, false)]),
        new MovementNumbers(3, [new(null, null, 21_601, null, false)]),
        new MovementNumbers(3, [new(8, null, 45, null, false)]),
        new MovementNumbers(3, [new(8, 8, null, null, false)]),
        new MovementNumbers(3, [new(12, 8, null, null, false)]),
        new MovementNumbers(3, [new(null, 8, null, null, false)]),
        new MovementNumbers(3, [new(8, 1001, null, null, false)]),
        new MovementNumbers(3, [new(null, 8, 45, null, false)]),
    ];

    [Theory]
    [MemberData(nameof(Refused))]
    public async Task Numbers_that_make_no_sense_are_refused(MovementNumbers? numbers)
    {
        var http = app.SignedIn();
        var day = await PlanAsync(http, [1], "Dips");
        Assert.Equal(HttpStatusCode.BadRequest, await SaveAsync(http, 1, day, false, numbers));
        await HasAsync(http, 1, None);
    }

    [Fact]
    public async Task The_most_numbers_that_the_rules_allow_are_saved()
    {
        var http = app.SignedIn();
        var day = await PlanAsync(http, [1], [.. Enumerable.Repeat("Dips", 100)]);
        MovementNumbers[] numbers = [.. Enumerable.Repeat(new MovementNumbers(50, [.. Enumerable.Repeat(new TargetNumbers(999, 1000, null, 9999, false), 50)]), 100)];
        Assert.Equal(HttpStatusCode.OK, await SaveAsync(http, 1, day, false, numbers));

        var saved = (await http.GetProgramAsync()).Weeks[0].Days.Single().Numbers;
        Assert.Equal(100, saved.Count);
        Assert.All(saved, movement => Assert.Equal(50, movement.Targets!.Count));
    }
}
