using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Workouts.Data;

namespace Workouts.Tests;

public class ChangedDateTests(WorkoutsFactory app) : IClassFixture<WorkoutsFactory>
{
    private static DateOnly Tomorrow => WeekTests.Today.AddDays(1);

    private static string AddressOf(DateOnly date) => $"{Programs.Address}/dates/{date:yyyy-MM-dd}";

    internal static async Task<HttpResponseMessage> ChangeAsync(HttpClient http, DateOnly date, Guid? dayId, Guid? programId = null) =>
        await http.PutAsJsonAsync(AddressOf(date), new { programId = programId ?? (await http.GetProgramAsync()).Id, dayId });

    private static async Task<(DateOnly, Guid?)[]> ChangesAsync(HttpClient http) =>
        [.. (await http.GetProgramAsync()).ChangedDates.Select(changed => (changed.Date, changed.DayId))];

    internal static async Task<Guid> AddDayAsync(HttpClient http, string title = "Push")
    {
        var added = await http.SendDayAsync(new JsonObject { ["title"] = title, ["movements"] = new JsonArray("Dips") });
        return (await added.Content.ReadFromJsonAsync<SavedDay>())!.Id;
    }

    private static int WeekdayOf(DateOnly date) => ((int)date.DayOfWeek + 6) % 7 + 1;

    /// <summary>Puts a day template in the program, in the week that a date from today on is in.</summary>
    internal static async Task PlanAsync(HttpClient http, DateOnly date, Guid dayId)
    {
        var program = await http.GetProgramAsync();
        var week = program.Weeks[(date.DayNumber - program.Start.DayNumber) / 7 % program.Weeks.Count];
        (await http.PutAsJsonAsync($"{Programs.Address}/weeks/{week.Id}/{WeekdayOf(date)}", new { dayId })).EnsureSuccessStatusCode();
    }

    /// <summary>Adds an empty program and makes it the current one.</summary>
    internal static async Task SwitchToNewAsync(HttpClient http)
    {
        var id = Guid.CreateVersion7();
        (await http.PostAsJsonAsync(SavedProgramTests.Address, new { id, name = "Cut", copyOf = (Guid?)null })).EnsureSuccessStatusCode();
        await SwitchAsync(http, id);
    }

    private static async Task SwitchAsync(HttpClient http, Guid programId) =>
        (await http.PutAsJsonAsync($"{SavedProgramTests.Address}/{programId}/current", new { WeekTests.Today })).EnsureSuccessStatusCode();

    private static async Task RefusesAsync(string reason, HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains(reason, await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task A_date_can_be_changed_again_and_undone_while_the_program_stays_the_same()
    {
        var http = app.SignedIn();
        var (push, run) = (await AddDayAsync(http), await AddDayAsync(http, "Run"));
        await PlanAsync(http, Tomorrow, push);
        Assert.Empty(await ChangesAsync(http));

        Assert.Equal(HttpStatusCode.OK, (await ChangeAsync(http, Tomorrow.AddDays(1), push)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await ChangeAsync(http, Tomorrow, run)).StatusCode);
        Assert.Equal([(Tomorrow, run), (Tomorrow.AddDays(1), push)], await ChangesAsync(http));

        Assert.Equal(HttpStatusCode.OK, (await ChangeAsync(http, Tomorrow, null)).StatusCode);
        Assert.Equal([(Tomorrow, null), (Tomorrow.AddDays(1), push)], await ChangesAsync(http));

        Assert.Equal(HttpStatusCode.OK, (await ChangeAsync(http, Tomorrow, push)).StatusCode); // What the program says.
        Assert.Equal(HttpStatusCode.OK, (await ChangeAsync(http, Tomorrow, push)).StatusCode); // The first answer got lost.
        Assert.Equal([(Tomorrow.AddDays(1), push)], await ChangesAsync(http));

        var day = Assert.Single(Assert.Single((await http.GetProgramAsync()).Weeks).Days);
        Assert.Equal((WeekdayOf(Tomorrow), push), (day.Weekday, day.DayId));
    }

    [Fact]
    public async Task What_was_chosen_is_kept_when_the_program_changed_after_the_page_was_opened()
    {
        var http = app.SignedIn();
        var (push, run) = (await AddDayAsync(http), await AddDayAsync(http, "Run"));
        await PlanAsync(http, Tomorrow, push);
        await PlanAsync(http, Tomorrow, run); // In another tab.

        await ChangeAsync(http, Tomorrow, push);
        Assert.Equal([(Tomorrow, push)], await ChangesAsync(http));
    }

    [Fact]
    public async Task The_week_that_the_date_is_in_decides_what_the_program_says()
    {
        var http = app.SignedIn();
        var push = await AddDayAsync(http);
        var program = await http.GetProgramAsync();
        (await http.AddWeekAsync(program.Id)).EnsureSuccessStatusCode();
        await PlanAsync(http, Tomorrow, push); // Only in the week that tomorrow is in.

        await ChangeAsync(http, Tomorrow.AddDays(6), push); // The day before it, a week later.
        await ChangeAsync(http, Tomorrow.AddDays(7), push); // The same weekday, in the other week.
        await ChangeAsync(http, Tomorrow, push);
        Assert.Equal([(Tomorrow.AddDays(6), push), (Tomorrow.AddDays(7), push)], await ChangesAsync(http));
    }

    [Fact]
    public async Task Only_days_that_can_be_up_to_a_week_ahead_can_be_changed()
    {
        var http = app.SignedIn();
        foreach (var date in new[] { DateOnly.MinValue, WeekTests.Today.AddDays(-1), WeekTests.Today.AddDays(9), DateOnly.MaxValue })
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await ChangeAsync(http, date, null)).StatusCode);
        }

        // Today and eight days ahead are only to come, or a week ahead, in some parts of the world.
        var day = await AddDayAsync(http);
        Assert.Equal(HttpStatusCode.OK, (await ChangeAsync(http, WeekTests.Today, day)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await ChangeAsync(http, WeekTests.Today.AddDays(8), day)).StatusCode);
        Assert.Equal([(WeekTests.Today, day), (WeekTests.Today.AddDays(8), day)], await ChangesAsync(http));
    }

    [Fact]
    public async Task People_only_change_their_own_program_and_with_their_own_templates()
    {
        var (ada, grace) = (app.SignedIn(), app.SignedIn());
        var (program, day) = ((await ada.GetProgramAsync()).Id, await AddDayAsync(ada));
        (await ChangeAsync(ada, Tomorrow, day)).EnsureSuccessStatusCode();

        await RefusesAsync("another program", await ChangeAsync(grace, Tomorrow, null, program));
        await RefusesAsync("template has been deleted", await ChangeAsync(grace, Tomorrow, day));
        Assert.Equal(HttpStatusCode.Unauthorized, (await ChangeAsync(app.CreateClient(), Tomorrow, null, program)).StatusCode);

        Assert.Equal([(Tomorrow, day)], await ChangesAsync(ada));
        Assert.Empty(await ChangesAsync(grace));
    }

    [Fact]
    public async Task Deleting_a_template_goes_back_to_the_program()
    {
        var http = app.SignedIn();
        var (push, run) = (await AddDayAsync(http), await AddDayAsync(http, "Run"));
        await PlanAsync(http, Tomorrow.AddDays(2), run);
        await ChangeAsync(http, Tomorrow, push);
        await ChangeAsync(http, Tomorrow.AddDays(1), run);
        await ChangeAsync(http, Tomorrow.AddDays(2), null);

        (await http.DeleteAsync($"{Days.Address}/{push}")).EnsureSuccessStatusCode();
        Assert.Equal([(Tomorrow.AddDays(1), run), (Tomorrow.AddDays(2), null)], await ChangesAsync(http));
    }

    [Fact]
    public async Task Deleting_a_template_waits_for_someone_who_is_choosing_it()
    {
        var http = app.SignedIn();
        var day = await AddDayAsync(http);
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<WorkoutsDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync(TestContext.Current.CancellationToken);

        // Holds the choice after it found the template, and before it is saved.
        await db.Database.ExecuteSqlAsync($"""LOCK TABLE "ChangedDates" IN SHARE ROW EXCLUSIVE MODE""", TestContext.Current.CancellationToken);
        var choosing = ChangeAsync(http, Tomorrow, day);
        await app.WaitForLocksAsync(1);
        var deleting = http.DeleteAsync($"{Days.Address}/{day}", TestContext.Current.CancellationToken);
        await app.WaitForLocksAsync(2);
        await transaction.CommitAsync(TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, (await choosing).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await deleting).StatusCode);
        Assert.Empty(await ChangesAsync(http));
    }

    [Fact]
    public async Task Choosing_a_template_that_is_being_deleted_is_refused()
    {
        var http = app.SignedIn();
        var day = await AddDayAsync(http);
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<WorkoutsDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync(TestContext.Current.CancellationToken);

        await db.Days.Where(template => template.Id == day).ExecuteDeleteAsync(TestContext.Current.CancellationToken);
        var choosing = ChangeAsync(http, Tomorrow, day);
        await app.WaitForLocksAsync(1);
        await transaction.CommitAsync(TestContext.Current.CancellationToken);

        await RefusesAsync("template has been deleted", await choosing);
    }

    [Fact]
    public async Task A_change_belongs_to_one_program_and_goes_with_it()
    {
        var http = app.SignedIn();
        var first = (await http.GetProgramAsync()).Id;
        var day = await AddDayAsync(http);
        await ChangeAsync(http, Tomorrow, day);

        await SwitchToNewAsync(http);
        var second = (await http.GetProgramAsync()).Id;
        Assert.Empty(await ChangesAsync(http));
        await RefusesAsync("another program", await ChangeAsync(http, Tomorrow.AddDays(1), null, first)); // From a page that was left open.

        await SwitchAsync(http, first);
        Assert.Equal([(Tomorrow, day)], await ChangesAsync(http));

        await SwitchAsync(http, second);
        Assert.Equal(HttpStatusCode.NoContent, (await http.DeleteAsync($"{SavedProgramTests.Address}/{first}")).StatusCode);
    }
}
