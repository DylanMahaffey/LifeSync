using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;

namespace Workouts.Tests;

public class SavedProgramTests(WorkoutsFactory app) : IClassFixture<WorkoutsFactory>
{
    public const string Address = "/api/programs";

    private static async Task<List<ProgramSummary>> ListAsync(HttpClient http) =>
        (await http.GetFromJsonAsync<List<ProgramSummary>>(Address, TestContext.Current.CancellationToken))!;

    private static Task<HttpResponseMessage> AddAsync(HttpClient http, string? name, Guid? copyOf = null, Guid? id = null) =>
        http.PostAsJsonAsync(Address, new { id = id ?? Guid.CreateVersion7(), name, copyOf });

    /// <summary>Adds a program, and returns it as it is now.</summary>
    private static async Task<ProgramDetails> AddedAsync(HttpClient http, string name, Guid? copyOf = null)
    {
        var response = await AddAsync(http, name, copyOf);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await OpenAsync(http, (await response.Content.ReadFromJsonAsync<SavedWeek>())!.Id);
    }

    private static async Task<ProgramDetails> OpenAsync(HttpClient http, Guid weekId) =>
        (await http.GetFromJsonAsync<ProgramDetails>($"{Programs.Address}/weeks/{weekId}", TestContext.Current.CancellationToken))!;

    private static Task<HttpResponseMessage> SwitchAsync(HttpClient http, Guid programId) =>
        http.PutAsJsonAsync($"{Address}/{programId}/current", new { WeekTests.Today });

    private static Task<HttpResponseMessage> SetWeekAsync(HttpClient http, Guid weekId) =>
        http.PutAsJsonAsync($"{Programs.Address}/current", new { weekId, WeekTests.Today });

    private static async Task<DayDetails> AddDayAsync(HttpClient http)
    {
        var added = await http.SendDayAsync(new JsonObject { ["title"] = "Push", ["movements"] = new JsonArray("Dips") });
        return (await http.GetFromJsonAsync<DayDetails>(added.Headers.Location))!;
    }

    private static async Task RefusesAsync(string reason, HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains(reason, await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    private static DateOnly ThisMonday => WeekTests.Today.AddDays(-(((int)WeekTests.Today.DayOfWeek + 6) % 7));

    [Fact]
    public async Task Everyone_starts_with_one_program_and_a_new_one_waits_next_to_it()
    {
        var http = app.SignedIn();
        var first = Assert.Single(await ListAsync(http));
        Assert.Equal(("My program", true, 1), (first.Name, first.IsCurrent, first.Weeks));

        var added = await AddedAsync(http, "  Cut  ");
        Assert.Equal(("Cut", false), (added.Name, added.IsCurrent));
        Assert.Empty(Assert.Single(added.Weeks).Days);
        Assert.Equal([(first.Id, true), (added.Id, false)], (await ListAsync(http)).Select(program => (program.Id, program.IsCurrent)));
        Assert.Equal(first.Id, (await http.GetProgramAsync()).Id);
    }

    [Fact]
    public async Task A_copy_has_the_same_weeks_in_the_same_order_and_changes_on_its_own()
    {
        var http = app.SignedIn();
        var day = await AddDayAsync(http);
        var original = await http.GetProgramAsync();
        for (var week = 0; week < 7; week++)
        {
            // Each week has the workout on another day, to tell them apart.
            var weekId = (await http.GetProgramAsync()).Weeks[^1].Id;
            var address = $"{Programs.Address}/weeks/{weekId}/{week + 1}";
            await http.PutAsJsonAsync(address, new { dayId = day.Id });
            var numbers = new { dayUpdatedAtUtc = day.UpdatedAtUtc, usesKilograms = true, movements = new[] { new MovementNumbers(week + 1, []) } };
            (await http.PutAsJsonAsync($"{address}/numbers", numbers)).EnsureSuccessStatusCode();
            if (week < 6)
            {
                (await http.AddWeekAsync(original.Id)).EnsureSuccessStatusCode();
                await http.DeleteAsync($"{Programs.Address}/weeks/{(await http.GetProgramAsync()).Weeks[^1].Id}/{week + 1}");
            }
        }

        original = await http.GetProgramAsync();
        var copy = await AddedAsync(http, "Copy", original.Id);
        Assert.Equal([1, 2, 3, 4, 5, 6, 7], copy.Weeks.Select(week => week.Days.Single().Weekday));
        Assert.Equivalent(original.Weeks.Select(week => week.Days), copy.Weeks.Select(week => week.Days), strict: true);
        Assert.Equal([day.Id], (await ListAsync(http))[1].DayIds);

        await http.DeleteAsync($"{Programs.Address}/weeks/{copy.Weeks[0].Id}/1");
        Assert.Empty((await OpenAsync(http, copy.Weeks[0].Id)).Weeks[0].Days);
        Assert.Equivalent(original, await http.GetProgramAsync(), strict: true);

        // A new week comes after those that were copied.
        var added = await (await http.AddWeekAsync(copy.Id)).Content.ReadFromJsonAsync<SavedWeek>();
        Assert.Equal(added!.Id, (await OpenAsync(http, copy.Weeks[0].Id)).Weeks[^1].Id);
    }

    [Fact]
    public async Task Switching_starts_the_other_program_at_its_first_week_and_keeps_the_first_one()
    {
        var http = app.SignedIn();
        var first = await http.GetProgramAsync();
        await http.AddWeekAsync(first.Id);
        var cut = await AddedAsync(http, "Cut", first.Id);
        first = await http.GetProgramAsync();
        await SetWeekAsync(http, first.Weeks[1].Id);
        first = await http.GetProgramAsync();
        Assert.Equal((ThisMonday.AddDays(-7), (DateOnly?)null), (first.Start, first.Since)); // They never switched.

        var started = await (await SwitchAsync(http, cut.Id)).Content.ReadFromJsonAsync<SavedWeek>();
        Assert.Equal(cut.Weeks[0].Id, started!.Id);
        var current = await http.GetProgramAsync();
        Assert.Equal((cut.Id, true, ThisMonday), (current.Id, current.IsCurrent, current.Start));
        Assert.Equal(WeekTests.Today, current.Since);
        Assert.Equal([false, true], (await ListAsync(http)).Select(program => program.IsCurrent));
        Assert.Equal(first.Weeks.Select(week => week.Id), (await OpenAsync(http, first.Weeks[0].Id)).Weeks.Select(week => week.Id));

        // A page that is still open from before can't switch back by accident, or start the program again.
        await RefusesAsync("You have switched to another program.", await SetWeekAsync(http, first.Weeks[1].Id));
        await SetWeekAsync(http, cut.Weeks[1].Id);
        Assert.Equal(HttpStatusCode.OK, (await SwitchAsync(http, cut.Id)).StatusCode);
        current = await http.GetProgramAsync();
        Assert.Equal((cut.Id, ThisMonday.AddDays(-7)), (current.Id, current.Start));
    }

    [Fact]
    public async Task The_current_program_is_read_whole_while_it_changes()
    {
        var http = app.SignedIn();
        var first = await http.GetProgramAsync();
        await http.AddWeekAsync(first.Id);
        await http.AddWeekAsync(first.Id);
        var cut = await AddedAsync(http, "Cut");

        // The first program goes on to its second week each time, so that the two have a different start.
        var switching = true;
        var reads = Enumerable.Range(0, 4).Select(async _ =>
        {
            while (Volatile.Read(ref switching))
            {
                var program = await http.GetProgramAsync();
                Assert.Equal(program.Id == cut.Id ? 1 : 3, program.Weeks.Count);
                Assert.True(program.Id == first.Id || program.Start == ThisMonday, "The start belongs to the other program.");
            }
        }).ToList();
        for (var round = 0; round < 60; round++)
        {
            await SwitchAsync(http, first.Id);
            await SetWeekAsync(http, (await OpenAsync(http, first.Weeks[0].Id)).Weeks[1].Id);
            await SwitchAsync(http, cut.Id);
        }

        Volatile.Write(ref switching, false);
        await Task.WhenAll(reads);
    }

    [Fact]
    public async Task Weeks_of_another_program_can_change_without_moving_the_current_week()
    {
        var http = app.SignedIn();
        var first = await http.GetProgramAsync();
        await http.AddWeekAsync(first.Id);
        await SetWeekAsync(http, (await http.GetProgramAsync()).Weeks[1].Id);
        var start = (await http.GetProgramAsync()).Start;

        var cut = await AddedAsync(http, "Cut");
        await http.AddWeekAsync(cut.Id);
        Assert.Equal(2, (await OpenAsync(http, cut.Weeks[0].Id)).Weeks.Count);
        Assert.Equal(HttpStatusCode.NoContent, (await http.DeleteAsync($"{Programs.Address}/weeks/{cut.Weeks[0].Id}?today={WeekTests.Today:O}")).StatusCode);
        Assert.Equal(start, (await http.GetProgramAsync()).Start);
        Assert.Equal(1, (await ListAsync(http))[1].Weeks);
    }

    [Fact]
    public async Task A_program_can_be_renamed_and_deleted_but_not_the_current_one()
    {
        var http = app.SignedIn();
        var cut = await AddedAsync(http, "Cut");
        Assert.Equal(HttpStatusCode.OK, (await http.PutAsJsonAsync($"{Address}/{cut.Id}", new { name = " Summer cut " })).StatusCode);
        Assert.Equal(["My program", "Summer cut"], (await ListAsync(http)).Select(program => program.Name));

        var current = (await http.GetProgramAsync()).Id;
        await RefusesAsync("It is your current program. Switch to another one first.", await http.DeleteAsync($"{Address}/{current}"));
        Assert.Equal(HttpStatusCode.NoContent, (await http.DeleteAsync($"{Address}/{cut.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await http.DeleteAsync($"{Address}/{cut.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await http.PutAsJsonAsync($"{Address}/{cut.Id}", new { name = "Cut" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await http.GetAsync($"{Programs.Address}/weeks/{cut.Weeks[0].Id}")).StatusCode);
        Assert.Equal(current, Assert.Single(await ListAsync(http)).Id);
    }

    [Fact]
    public async Task Names_are_checked_and_there_is_a_limit()
    {
        var http = app.SignedIn();
        var current = (await http.GetProgramAsync()).Id;
        foreach (var name in new[] { null, "", "  ", new string('a', 101) })
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await AddAsync(http, name)).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await http.PutAsJsonAsync($"{Address}/{current}", new { name })).StatusCode);
        }

        await RefusesAsync("The program to copy has been deleted.", await AddAsync(http, "Copy", Guid.CreateVersion7()));
        for (var programs = 1; programs < SavedProgramEndpoints.MostPrograms; programs++)
        {
            (await AddAsync(http, new string('a', 100))).EnsureSuccessStatusCode();
        }

        await RefusesAsync("You can have up to 50 programs.", await AddAsync(http, "One more"));
        var last = (await ListAsync(http))[^1].Id;
        Assert.Equal(HttpStatusCode.OK, (await AddAsync(http, "Again", id: last)).StatusCode); // It is already there.
        Assert.Equal(SavedProgramEndpoints.MostPrograms, (await ListAsync(http)).Count);
    }

    [Fact]
    public async Task Adding_a_program_again_only_renames_it()
    {
        var http = app.SignedIn();
        var first = await http.GetProgramAsync();
        await http.AddWeekAsync(first.Id);
        var id = Guid.CreateVersion7();
        var added = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => AddAsync(http, "Cot", first.Id, id)));
        var weekIds = await Task.WhenAll(added.Select(async response => (await response.Content.ReadFromJsonAsync<SavedWeek>())!.Id));
        var program = await OpenAsync(http, Assert.Single(weekIds.Distinct()));
        Assert.Equal((id, 2, weekIds[0]), (program.Id, program.Weeks.Count, program.Weeks[0].Id));

        // Its weeks stay, also when the program that it was copied from has changed.
        await http.AddWeekAsync(first.Id);
        Assert.Equal(HttpStatusCode.OK, (await AddAsync(http, " Cut ", first.Id, id)).StatusCode);
        Assert.Equal([("My program", 3), ("Cut", 2)], (await ListAsync(http)).Select(listed => (listed.Name, listed.Weeks)));

        // Someone else can't rename it.
        var other = app.SignedIn();
        Assert.Equal(HttpStatusCode.Conflict, (await AddAsync(other, "Mine", id: id)).StatusCode);
        Assert.Single(await ListAsync(other));
        Assert.Equal("Cut", (await ListAsync(http))[1].Name);
        Assert.Equal(HttpStatusCode.BadRequest, (await AddAsync(http, "Cut", id: Guid.NewGuid())).StatusCode);
    }

    [Fact]
    public async Task There_is_one_current_program_after_changes_at_the_same_time()
    {
        var http = app.SignedIn();
        var programs = new List<ProgramDetails> { await http.GetProgramAsync() };
        foreach (var name in new[] { "Cut", "Bulk" })
        {
            programs.Add(await AddedAsync(http, name));
        }

        for (var round = 0; round < 10; round++)
        {
            await Task.WhenAll(programs.Select(program => SwitchAsync(http, program.Id)));
            Assert.Single(await ListAsync(http), program => program.IsCurrent);
        }

        // Whichever comes first, the current program is never deleted.
        await SwitchAsync(http, programs[0].Id);
        await Task.WhenAll(
            SwitchAsync(http, programs[1].Id),
            http.DeleteAsync($"{Address}/{programs[1].Id}"));
        Assert.Single(await ListAsync(http), program => program.IsCurrent);
    }

    [Fact]
    public async Task People_only_reach_their_own_programs()
    {
        var (ada, grace) = (app.SignedIn(), app.SignedIn());
        var cut = await AddedAsync(ada, "Cut");

        await RefusesAsync("The program to copy has been deleted.", await AddAsync(grace, "Copy", cut.Id));
        Assert.Equal(HttpStatusCode.NotFound, (await grace.PutAsJsonAsync($"{Address}/{cut.Id}", new { name = "Mine" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await grace.DeleteAsync($"{Address}/{cut.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await SetWeekAsync(grace, cut.Weeks[0].Id)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await SwitchAsync(grace, cut.Id)).StatusCode);
        Assert.Single(await ListAsync(grace));
        Assert.Equal(["My program", "Cut"], (await ListAsync(ada)).Select(program => program.Name));
    }
}
