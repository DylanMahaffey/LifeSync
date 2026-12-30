using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Workouts.Data;

namespace Workouts.Tests;

public class SuggestionTests(WorkoutsFactory app) : IClassFixture<WorkoutsFactory>
{
    private const string Address = $"{Programs.Address}/suggestions";

    private static readonly MovementNumbers FiveReps = new(1, [new(5, null, null, 100, false)]);

    private static DateOnly ThisMonday => WeekTests.Today.AddDays(-(((int)WeekTests.Today.DayOfWeek + 6) % 7));

    private static async Task<SuggestionsDetails> GetAsync(HttpClient http, DateOnly? today = null) =>
        (await http.GetFromJsonAsync<SuggestionsDetails>($"{Address}?today={today ?? WeekTests.Today:O}", TestContext.Current.CancellationToken))!;

    /// <summary>Someone who does two movements every Monday, each for one set of five.</summary>
    private Task<HttpClient> WithMondayAsync() => WithDaysAsync(1);

    /// <summary>Someone who does two movements on each of these days, each for one set of five.</summary>
    private async Task<HttpClient> WithDaysAsync(params int[] weekdays)
    {
        var http = app.SignedIn();
        var added = await http.PostAsJsonAsync("/api/days", new JsonObject { ["title"] = "Push", ["movements"] = new JsonArray("Press", "Dips") });
        var day = (await http.GetFromJsonAsync<DayDetails>(added.Headers.Location))!;
        foreach (var weekday in weekdays)
        {
            (await http.PutAsJsonAsync(await http.DayAddressAsync(weekday), new { dayId = day.Id })).EnsureSuccessStatusCode();
            await SaveNumbersAsync(http, weekday, FiveReps, FiveReps);
        }

        return http;
    }

    private static async Task SaveNumbersAsync(HttpClient http, int weekday, params MovementNumbers[] movements)
    {
        var day = (await http.GetFromJsonAsync<List<DayDetails>>("/api/days"))!.Single();
        (await http.PutAsJsonAsync($"{await http.DayAddressAsync(weekday)}/numbers", new { dayUpdatedAtUtc = day.UpdatedAtUtc, usesKilograms = false, movements }))
            .EnsureSuccessStatusCode();
    }

    private static async Task LogAsync(HttpClient http, DateOnly date, int pressReps, int dipsReps, bool isFinished = true)
    {
        LoggedMovementInput Did(string name, int reps) => new(name, FiveReps, [new(reps, null, null, 100, false)]);
        var workout = new WorkoutInput(date, "Push", isFinished, [Did("Press", pressReps), Did("Dips", dipsReps)]);
        (await http.PostAsJsonAsync("/api/workouts", new NewWorkout(Guid.CreateVersion7(), workout))).EnsureSuccessStatusCode();
    }

    /// <summary>Lets the program have started on this Monday. People can only do that by waiting.</summary>
    private Task StartAsync(HttpClient http, DateOnly monday, DateOnly? logsCountFrom = null) => ChangePersonAsync(http, person =>
    {
        (person.ProgramStart, person.LogsCountFrom) = (monday, logsCountFrom);
        (person.LastRoundStart, person.LastRoundEnd) = (null, null);
    });

    private async Task ChangePersonAsync(HttpClient http, Action<Person> change)
    {
        var programId = (await http.GetProgramAsync()).Id;
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<WorkoutsDbContext>();
        change(await db.People.SingleAsync(
            person => db.Programs.Any(program => program.Id == programId && program.OwnerId == person.Id), TestContext.Current.CancellationToken));
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    private static Task<HttpResponseMessage> SetSeenAsync(HttpClient http, DateOnly? roundEnd) =>
        http.PutAsJsonAsync($"{Address}/seen", new { roundEnd });

    [Fact]
    public async Task The_last_finished_round_says_what_to_change()
    {
        var http = await WithMondayAsync();
        await LogAsync(http, ThisMonday.AddDays(-14), 5, 4);
        await LogAsync(http, ThisMonday.AddDays(-7), 6, 4);
        await LogAsync(http, ThisMonday, 1, 5); // This round isn't finished yet.
        await LogAsync(http, ThisMonday.AddDays(-6), 1, 5, isFinished: false);

        var suggestions = await GetAsync(http);
        Assert.Equal((true, true), (suggestions.IsOn, suggestions.IsNew));
        var day = Assert.Single(suggestions.Days);
        var program = await http.GetProgramAsync();
        Assert.Equal((program.Weeks[0].Id, 1, program.Weeks[0].Days[0].DayId), (day.WeekId, day.Weekday, day.DayId));
        Assert.Equal([Suggestion.Up, Suggestion.Down], day.Movements);
        Assert.Contains("\"Up\"", await http.GetStringAsync($"{Address}?today={WeekTests.Today:O}", TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task There_are_none_without_a_finished_round_or_a_reason()
    {
        var http = await WithMondayAsync();
        Assert.Empty((await GetAsync(http)).Days);
        await LogAsync(http, ThisMonday, 5, 5);
        Assert.Empty((await GetAsync(http)).Days);

        await LogAsync(http, ThisMonday.AddDays(-7), 4, 4);
        var suggestions = await GetAsync(http);
        Assert.Equal((true, false), (suggestions.IsOn, suggestions.IsNew));
        Assert.Empty(suggestions.Days);
    }

    [Fact]
    public async Task The_same_movement_on_several_days_counts_as_one()
    {
        // Each day has one bad workout, which together are two for the second movement.
        var http = await WithDaysAsync(1, 4);
        await LogAsync(http, ThisMonday.AddDays(-7), 5, 4);
        await LogAsync(http, ThisMonday.AddDays(-4), 5, 4);
        var days = (await GetAsync(http)).Days;
        Assert.Equal([1, 4], days.Select(day => day.Weekday));
        Assert.All(days, day => Assert.Equal([Suggestion.Up, Suggestion.Down], day.Movements));

        // With its own numbers, a day only has its own logs, and these had other numbers as their plan.
        await SaveNumbersAsync(http, 4, new(1, [new(8, null, null, 80, false)]), FiveReps);
        days = (await GetAsync(http)).Days;
        Assert.Equal([Suggestion.Up, Suggestion.Down], days[0].Movements);
        Assert.Equal([null, Suggestion.Down], days[1].Movements);
    }

    [Fact]
    public async Task A_program_of_two_weeks_is_finished_after_both()
    {
        var http = await WithMondayAsync();
        var weeks = await AddWeekAsync(http);
        await StartAsync(http, ThisMonday.AddDays(-7));
        await LogAsync(http, ThisMonday.AddDays(-7), 5, 5);
        Assert.Empty((await GetAsync(http)).Days);

        // Both weeks have the same numbers, so both get what the logs say about them.
        await StartAsync(http, ThisMonday.AddDays(-14));
        await LogAsync(http, ThisMonday.AddDays(-14), 5, 4);
        var days = (await GetAsync(http)).Days;
        Assert.Equal(weeks.Select(week => week.Id), days.Select(day => day.WeekId));
        Assert.All(days, day => Assert.Equal([Suggestion.Up, null], day.Movements));
    }

    [Fact]
    public async Task Changing_the_weeks_keeps_what_the_last_round_says_and_switching_doesnt()
    {
        var http = await WithMondayAsync();
        await LogAsync(http, ThisMonday.AddDays(-14), 1, 4);
        await LogAsync(http, ThisMonday.AddDays(-7), 5, 4);
        var weeks = await AddWeekAsync(http);
        var days = (await GetAsync(http)).Days;
        Assert.Equal(2, days.Count);
        Assert.All(days, day => Assert.Equal([Suggestion.Up, Suggestion.Down], day.Movements));

        await ChooseWeekAsync(http, weeks[1].Id);
        (await http.DeleteAsync($"{Programs.Address}/weeks/{weeks[1].Id}?today={WeekTests.Today:O}")).EnsureSuccessStatusCode();
        Assert.True((await GetAsync(http)).IsNew);

        var copy = await http.PostAsJsonAsync(SavedProgramTests.Address, new { name = "Copy", copyOf = (await http.GetProgramAsync()).Id });
        copy.EnsureSuccessStatusCode();
        var copied = (await http.GetFromJsonAsync<List<ProgramSummary>>(SavedProgramTests.Address))!.Single(program => !program.IsCurrent);
        (await http.PutAsJsonAsync($"{SavedProgramTests.Address}/{copied.Id}/current", new { WeekTests.Today })).EnsureSuccessStatusCode();
        Assert.Empty((await GetAsync(http)).Days);

        // Also not when choosing a later week puts the start of the program before the switch.
        await ChangePersonAsync(http, person => person.ProgramStart = ThisMonday.AddDays(-14));
        Assert.Empty((await GetAsync(http)).Days);
    }

    private static async Task<IReadOnlyList<WeekDetails>> AddWeekAsync(HttpClient http)
    {
        var programId = (await http.GetProgramAsync()).Id;
        (await http.PostAsJsonAsync($"{Programs.Address}/weeks", new { programId, WeekTests.Today })).EnsureSuccessStatusCode();
        return (await http.GetProgramAsync()).Weeks;
    }

    private static async Task ChooseWeekAsync(HttpClient http, Guid weekId) =>
        (await http.PutAsJsonAsync($"{Programs.Address}/current", new { weekId, WeekTests.Today })).EnsureSuccessStatusCode();

    [Fact]
    public async Task Changing_the_weeks_after_a_break_loses_nothing()
    {
        var http = await WithMondayAsync();
        await LogAsync(http, ThisMonday.AddDays(-21), 5, 5);
        var weeks = await AddWeekAsync(http);
        Assert.Equal(2, (await GetAsync(http)).Days.Count);
        await ChooseWeekAsync(http, weeks[1].Id);
        Assert.Equal(2, (await GetAsync(http)).Days.Count);
    }

    [Fact]
    public async Task A_round_that_began_halfway_only_has_its_own_logs()
    {
        // Someone finished a round of two weeks, and then went on with the second one, which ends the next round.
        var http = await WithMondayAsync();
        await AddWeekAsync(http);
        await LogAsync(http, ThisMonday.AddDays(-14), 5, 1);
        await StartAsync(http, ThisMonday.AddDays(-14));
        await ChangePersonAsync(http, person =>
            (person.LastRoundStart, person.LastRoundEnd) = (ThisMonday.AddDays(-28), ThisMonday.AddDays(-7)));
        await LogAsync(http, ThisMonday.AddDays(-7), 4, 5);
        var days = (await GetAsync(http)).Days;
        Assert.Equal(2, days.Count);
        Assert.All(days, day => Assert.Equal([null, Suggestion.Up], day.Movements));
    }

    [Fact]
    public async Task Logs_from_before_switching_never_count()
    {
        // Choosing a later week right after the switch puts the start of the program before it.
        var http = await WithMondayAsync();
        await StartAsync(http, ThisMonday.AddDays(-14), logsCountFrom: ThisMonday.AddDays(-7));
        await LogAsync(http, ThisMonday.AddDays(-14), 5, 4);
        Assert.Empty((await GetAsync(http)).Days);
        await LogAsync(http, ThisMonday.AddDays(-7), 5, 4);
        Assert.Equal([Suggestion.Up, null], Assert.Single((await GetAsync(http)).Days).Movements);
    }

    [Fact]
    public async Task Workouts_from_before_the_program_started_say_nothing()
    {
        var http = await WithMondayAsync();
        await StartAsync(http, ThisMonday);
        await LogAsync(http, ThisMonday.AddDays(-7), 5, 5);
        Assert.Empty((await GetAsync(http)).Days);
    }

    [Fact]
    public async Task A_break_loses_nothing()
    {
        var http = await WithMondayAsync();
        await LogAsync(http, ThisMonday.AddDays(-35), 5, 5);
        Assert.Equal([Suggestion.Up, Suggestion.Up], Assert.Single((await GetAsync(http)).Days).Movements);
    }

    [Fact]
    public async Task Changing_the_numbers_answers_the_suggestion()
    {
        var http = await WithMondayAsync();
        await LogAsync(http, ThisMonday.AddDays(-7), 5, 5);
        await SaveNumbersAsync(http, 1, new(1, [new(5, null, null, 105, false)]), FiveReps);
        Assert.Equal([null, Suggestion.Up], Assert.Single((await GetAsync(http)).Days).Movements);
    }

    [Fact]
    public async Task They_are_only_new_until_the_person_has_seen_them()
    {
        var http = await WithMondayAsync();
        await LogAsync(http, ThisMonday.AddDays(-7), 5, 5);
        Assert.Equal(ThisMonday, (await GetAsync(http)).RoundEnd);

        // A page that was left open closes the message about the round before.
        Assert.Equal(HttpStatusCode.NoContent, (await SetSeenAsync(http, ThisMonday.AddDays(-7))).StatusCode);
        Assert.True((await GetAsync(http)).IsNew);

        await SetSeenAsync(http, ThisMonday);
        await SetSeenAsync(http, ThisMonday.AddDays(-7));
        var suggestions = await GetAsync(http);
        Assert.False(suggestions.IsNew);
        Assert.NotEmpty(suggestions.Days);
        Assert.Equal(HttpStatusCode.BadRequest, (await SetSeenAsync(http, null)).StatusCode);
    }

    [Fact]
    public async Task A_date_in_the_future_cant_hide_later_ones()
    {
        var http = await WithMondayAsync();
        await LogAsync(http, ThisMonday.AddDays(-7), 5, 5);
        foreach (var date in new[] { DateOnly.MaxValue, WeekTests.Today.AddDays(4) })
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await SetSeenAsync(http, date)).StatusCode);
        }

        Assert.True((await GetAsync(http)).IsNew);

        // East of the server, it can already be the next day.
        Assert.Equal(HttpStatusCode.NoContent, (await SetSeenAsync(http, WeekTests.Today.AddDays(1))).StatusCode);
    }

    [Fact]
    public async Task They_can_be_turned_off_and_on_again()
    {
        var http = await WithMondayAsync();
        await LogAsync(http, ThisMonday.AddDays(-7), 5, 5);
        (await http.PutAsJsonAsync(Address, new { isOn = false })).EnsureSuccessStatusCode();
        var suggestions = await GetAsync(http);
        Assert.Equal((false, false), (suggestions.IsOn, suggestions.IsNew));
        Assert.Empty(suggestions.Days);

        (await http.PutAsJsonAsync(Address, new { isOn = true })).EnsureSuccessStatusCode();
        Assert.Single((await GetAsync(http)).Days);
        Assert.Equal(HttpStatusCode.BadRequest, (await http.PutAsJsonAsync(Address, new { })).StatusCode);
    }

    [Fact]
    public async Task People_only_see_and_change_their_own()
    {
        var ada = await WithMondayAsync();
        await LogAsync(ada, ThisMonday.AddDays(-7), 5, 5);
        var grace = await WithMondayAsync();
        Assert.Empty((await GetAsync(grace)).Days);
        (await grace.PutAsJsonAsync(Address, new { isOn = false })).EnsureSuccessStatusCode();
        (await SetSeenAsync(grace, ThisMonday)).EnsureSuccessStatusCode();
        Assert.True((await GetAsync(ada)).IsNew);

        var nobody = app.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await nobody.GetAsync($"{Address}?today={WeekTests.Today:O}", TestContext.Current.CancellationToken)).StatusCode);
    }
}
