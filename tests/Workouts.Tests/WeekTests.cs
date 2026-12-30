using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Workouts.Data;

namespace Workouts.Tests;

public class WeekTests(WorkoutsFactory app) : IClassFixture<WorkoutsFactory>
{
    public static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);

    private static async Task<HttpResponseMessage> AddAsync(HttpClient http, DateOnly today) =>
        await http.AddWeekAsync((await http.GetProgramAsync()).Id, today: today);

    private static async Task AddAsync(HttpClient http, int weeks)
    {
        for (var week = 0; week < weeks; week++)
        {
            (await AddAsync(http, Today)).EnsureSuccessStatusCode();
        }
    }

    private static async Task<HttpStatusCode> DeleteAsync(HttpClient http, Guid weekId, DateOnly? today = null) =>
        (await http.DeleteAsync($"{Programs.Address}/weeks/{weekId}?today={today ?? Today:O}")).StatusCode;

    private static async Task<HttpStatusCode> SetCurrentAsync(HttpClient http, Guid? weekId, DateOnly? today = null) =>
        (await http.PutAsJsonAsync($"{Programs.Address}/current", new { weekId, today = today ?? Today })).StatusCode;

    /// <summary>The place of the week that has today, counted from the start as the pages do.</summary>
    private static async Task<int> CurrentAsync(HttpClient http)
    {
        var program = await http.GetProgramAsync();
        Assert.Equal(DayOfWeek.Monday, program.Start.DayOfWeek);
        var weeksAgo = (int)Math.Floor((Today.DayNumber - program.Start.DayNumber) / 7.0);
        return ((weeksAgo % program.Weeks.Count) + program.Weeks.Count) % program.Weeks.Count;
    }

    private static async Task<List<Guid>> WeekIdsAsync(HttpClient http) =>
        [.. (await http.GetProgramAsync()).Weeks.Select(week => week.Id)];

    [Fact]
    public async Task A_new_week_is_a_copy_of_the_last_one_and_changes_on_its_own()
    {
        var http = app.SignedIn();
        var added = await http.SendDayAsync(new JsonObject { ["title"] = "Push", ["movements"] = new JsonArray("Dips", "Plank") });
        var day = (await http.GetFromJsonAsync<DayDetails>(added.Headers.Location))!;
        var monday = await http.DayAddressAsync(1);
        await http.PutAsJsonAsync(monday, new { dayId = day.Id });
        MovementNumbers[] numbers = [new(2, [new(8, 12, null, 62.5m, true), new(6, null, null, null, false)]), new(1, [new(null, null, 90, null, false)])];
        (await http.PutAsJsonAsync($"{monday}/numbers", new { dayUpdatedAtUtc = day.UpdatedAtUtc, usesKilograms = true, movements = numbers })).EnsureSuccessStatusCode();

        var saved = await (await AddAsync(http, Today)).Content.ReadFromJsonAsync<SavedWeek>();
        var weeks = (await http.GetProgramAsync()).Weeks;
        Assert.Equal([weeks[0].Id, saved!.Id], weeks.Select(week => week.Id));
        Assert.Equivalent(weeks[0].Days, weeks[1].Days, strict: true);
        Assert.Equivalent(numbers, weeks[1].Days.Single().Numbers, strict: true);

        await http.DeleteAsync(monday);
        await http.PutAsJsonAsync($"{Programs.Address}/weeks/{saved.Id}/5", new { dayId = day.Id });
        weeks = (await http.GetProgramAsync()).Weeks;
        Assert.Empty(weeks[0].Days);
        Assert.Equal([1, 5], weeks[1].Days.Select(planned => planned.Weekday));
    }

    [Fact]
    public async Task The_current_week_can_be_chosen_and_stays_when_weeks_are_added()
    {
        var http = app.SignedIn();
        await AddAsync(http, 2);
        var weekIds = await WeekIdsAsync(http);
        for (var place = 0; place < 3; place++)
        {
            Assert.Equal(HttpStatusCode.OK, await SetCurrentAsync(http, weekIds[place]));
            Assert.Equal(place, await CurrentAsync(http));
        }

        await AddAsync(http, 2);
        Assert.Equal(2, await CurrentAsync(http));
        Assert.Equal(5, (await WeekIdsAsync(http)).Count);
    }

    [Fact]
    public async Task The_first_week_is_the_current_one_until_someone_changes_it()
    {
        var http = app.SignedIn();
        await AddAsync(http, 1);
        Assert.Equal(0, await CurrentAsync(http));
    }

    [Theory]
    [InlineData(2, 0, 1)] // One before the current week: the same week is now one place earlier.
    [InlineData(1, 2, 1)] // One after it: nothing moves.
    [InlineData(1, 1, 1)] // The current one: the next takes its place.
    [InlineData(2, 2, 0)] // The current one at the end: the first one is next.
    public async Task Deleting_a_week_keeps_the_place_in_the_program(int current, int deleted, int expected)
    {
        var http = app.SignedIn();
        await AddAsync(http, 2);
        var weekIds = await WeekIdsAsync(http);
        await SetCurrentAsync(http, weekIds[current]);

        Assert.Equal(HttpStatusCode.NoContent, await DeleteAsync(http, weekIds[deleted]));
        Assert.Equal(weekIds.Where(id => id != weekIds[deleted]), await WeekIdsAsync(http));
        Assert.Equal(expected, await CurrentAsync(http));
        Assert.Equal(HttpStatusCode.NotFound, await DeleteAsync(http, weekIds[deleted]));
    }

    [Fact]
    public async Task There_is_always_one_week_and_never_more_than_the_limit()
    {
        var http = app.SignedIn();
        var only = Assert.Single(await WeekIdsAsync(http));
        var refused = await http.DeleteAsync($"{Programs.Address}/weeks/{only}?today={Today:O}");
        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        Assert.Contains("A program needs at least one week.", await refused.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));

        await AddAsync(http, ProgramEndpoints.MostWeeks - 1);
        refused = await AddAsync(http, Today);
        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        Assert.Contains("A program can have up to 52 weeks.", await refused.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        var weekIds = await WeekIdsAsync(http);
        Assert.Equal(ProgramEndpoints.MostWeeks, weekIds.Count);
        Assert.Equal(HttpStatusCode.OK, (await http.AddWeekAsync((await http.GetProgramAsync()).Id, weekIds[^2])).StatusCode); // It is already there.
    }

    [Fact]
    public async Task Adding_a_week_again_returns_the_one_that_was_added()
    {
        var http = app.SignedIn();
        var programId = (await http.GetProgramAsync()).Id;
        var first = Assert.Single(await WeekIdsAsync(http));
        var added = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => http.AddWeekAsync(programId, first)));
        var second = Assert.Single((await Task.WhenAll(added.Select(ReadIdAsync))).Distinct());
        Assert.Equal([first, second], await WeekIdsAsync(http));
        Assert.Equal(0, await CurrentAsync(http));

        // The page still shows only the first week, while there are more.
        var third = await ReadIdAsync(await http.AddWeekAsync(programId, second));
        Assert.Equal(second, await ReadIdAsync(await http.AddWeekAsync(programId, first)));
        Assert.Equal([first, second, third], await WeekIdsAsync(http));

        static async Task<Guid> ReadIdAsync(HttpResponseMessage response) => (await response.Content.ReadFromJsonAsync<SavedWeek>())!.Id;
    }

    [Fact]
    public async Task A_week_is_not_added_after_one_that_is_gone()
    {
        var http = app.SignedIn();
        await AddAsync(http, 1);
        var weekIds = await WeekIdsAsync(http);
        await DeleteAsync(http, weekIds[1]);

        var programId = (await http.GetProgramAsync()).Id;
        var refused = await http.AddWeekAsync(programId, weekIds[1]);
        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        Assert.Contains("The last week on this page has been deleted.", await refused.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal([weekIds[0]], await WeekIdsAsync(http));
    }

    [Fact]
    public async Task Changes_at_the_same_time_wait_for_each_other()
    {
        var http = app.SignedIn();
        for (var round = 0; round < 15; round++)
        {
            var weekId = (await WeekIdsAsync(http))[^1];
            var days = new List<DayDetails>();
            foreach (var weekday in new[] { 1, 2 })
            {
                var added = await http.SendDayAsync(new JsonObject { ["title"] = "Push", ["movements"] = new JsonArray("Dips") });
                days.Add((await http.GetFromJsonAsync<DayDetails>(added.Headers.Location))!);
                await http.PutAsJsonAsync($"{Programs.Address}/weeks/{weekId}/{weekday}", new { dayId = days[^1].Id });
            }

            var numbers = new { dayUpdatedAtUtc = days[0].UpdatedAtUtc, usesKilograms = true, movements = new[] { new MovementNumbers(3, []) } };
            var responses = await Task.WhenAll(
                http.PutAsJsonAsync($"{Programs.Address}/weeks/{weekId}/1/numbers", numbers),
                AddAsync(http, Today),
                http.DeleteAsync($"/api/days/{days[1].Id}"),
                http.PutAsJsonAsync($"{Programs.Address}/weeks/{weekId}/1/numbers", numbers));
            Assert.All(responses, response => Assert.True(response.IsSuccessStatusCode, $"{response.RequestMessage}: {response.StatusCode}"));
        }
    }

    [Fact]
    public async Task A_week_and_a_day_template_in_it_can_be_deleted_at_the_same_time()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var http = app.SignedIn();
        await AddAsync(http, 1);
        var weekId = (await WeekIdsAsync(http))[0];
        var added = await http.SendDayAsync(new JsonObject { ["title"] = "Push", ["movements"] = new JsonArray("Dips") });
        var day = (await http.GetFromJsonAsync<DayDetails>(added.Headers.Location))!;
        var monday = await http.DayAddressAsync(1);
        await http.PutAsJsonAsync(monday, new { dayId = day.Id });
        var numbers = new { dayUpdatedAtUtc = day.UpdatedAtUtc, usesKilograms = true, movements = new[] { new MovementNumbers(3, []) } };
        (await http.PutAsJsonAsync($"{monday}/numbers", numbers)).EnsureSuccessStatusCode();

        // Both need these numbers. Holding on to them until both are waiting makes sure that they overlap.
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<WorkoutsDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.Database.ExecuteSqlAsync($"""SELECT 1 FROM "PlannedMovements" WHERE "WeekId" = {weekId} FOR UPDATE""", cancellationToken);
        var deletesWeek = DeleteAsync(http, weekId);
        await WaitForAsync(1);
        var deletesDay = http.DeleteAsync($"/api/days/{day.Id}");
        await WaitForAsync(2);
        await transaction.CommitAsync(cancellationToken);

        Assert.Equal(HttpStatusCode.NoContent, await deletesWeek);
        Assert.Equal(HttpStatusCode.NoContent, (await deletesDay).StatusCode);
    }

    /// <summary>Waits until this many requests are held up by what another one has locked.</summary>
    private async Task WaitForAsync(int requests)
    {
        using var scope = app.Services.CreateScope(); // Its own connection, because a transaction keeps seeing the same activity.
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

    [Fact]
    public async Task People_only_reach_their_own_weeks()
    {
        var (ada, grace) = (app.SignedIn(), app.SignedIn());
        await AddAsync(ada, 1);
        await AddAsync(grace, 1);
        var weekIds = await WeekIdsAsync(ada);

        Assert.Equal(HttpStatusCode.NotFound, await SetCurrentAsync(grace, weekIds[1]));
        Assert.Equal(HttpStatusCode.NotFound, await DeleteAsync(grace, weekIds[1]));
        Assert.Equal(HttpStatusCode.NotFound, (await grace.GetAsync($"{Programs.Address}/weeks/{weekIds[1]}")).StatusCode);
        var added = await grace.AddWeekAsync((await ada.GetProgramAsync()).Id, weekIds[1]);
        Assert.Equal(HttpStatusCode.NotFound, added.StatusCode);
        Assert.Equal(weekIds, await WeekIdsAsync(ada));
        Assert.Equal(0, await CurrentAsync(ada));
    }

    [Fact]
    public async Task A_date_that_cannot_be_today_is_refused()
    {
        var http = app.SignedIn();
        await AddAsync(http, 1);
        var weekIds = await WeekIdsAsync(http);
        foreach (var today in new[] { Today.AddDays(-3), Today.AddDays(3), DateOnly.MinValue, DateOnly.MaxValue })
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await AddAsync(http, today)).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, await SetCurrentAsync(http, weekIds[1], today));
            Assert.Equal(HttpStatusCode.BadRequest, await DeleteAsync(http, weekIds[1], today));
        }

        var programId = (await http.GetProgramAsync()).Id;
        Assert.Equal(HttpStatusCode.BadRequest, (await http.PostAsJsonAsync($"{Programs.Address}/weeks", new { programId, lastWeekId = weekIds[1] })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await http.PostAsJsonAsync($"{Programs.Address}/weeks", new { programId, Today })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, await SetCurrentAsync(http, null));
        Assert.Equal(weekIds, await WeekIdsAsync(http));
    }
}
