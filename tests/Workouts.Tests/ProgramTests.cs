using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;

namespace Workouts.Tests;

public class ProgramTests(WorkoutsFactory app) : IClassFixture<WorkoutsFactory>
{
    private static async Task<Guid> AddDayAsync(HttpClient http, string title)
    {
        var response = await http.PostAsJsonAsync("/api/days", new JsonObject { ["title"] = title, ["movements"] = new JsonArray("Dips") });
        return (await response.Content.ReadFromJsonAsync<SavedDay>())!.Id;
    }

    private static async Task<HttpStatusCode> ChooseAsync(HttpClient http, int weekday, Guid? dayId) =>
        (await http.PutAsJsonAsync(await http.DayAddressAsync(weekday), new { dayId })).StatusCode;

    private static async Task<List<(int Weekday, Guid DayId)>> WeekAsync(HttpClient http) =>
        [.. (await http.GetProgramAsync()).Weeks.Single().Days.Select(day => (day.Weekday, day.DayId))];

    [Fact]
    public async Task The_week_comes_back_as_it_was_chosen()
    {
        var http = app.SignedIn();
        Assert.Empty(await WeekAsync(http));
        var (push, pull) = (await AddDayAsync(http, "Push"), await AddDayAsync(http, "Pull"));

        Assert.Equal(HttpStatusCode.NoContent, await ChooseAsync(http, 7, push));
        Assert.Equal(HttpStatusCode.NoContent, await ChooseAsync(http, 1, push));
        Assert.Equal(HttpStatusCode.NoContent, await ChooseAsync(http, 3, push));
        Assert.Equal(HttpStatusCode.NoContent, await ChooseAsync(http, 3, pull)); // Replaces the last choice.
        Assert.Equal([(1, push), (3, pull), (7, push)], await WeekAsync(http));
    }

    [Fact]
    public async Task A_day_can_become_a_rest_day_again()
    {
        var http = app.SignedIn();
        var push = await AddDayAsync(http, "Push");
        await ChooseAsync(http, 1, push);
        await ChooseAsync(http, 2, push);

        var monday = await http.DayAddressAsync(1);
        Assert.Equal(HttpStatusCode.NoContent, (await http.DeleteAsync(monday)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await http.DeleteAsync(monday)).StatusCode); // Already one.
        Assert.Equal([(2, push)], await WeekAsync(http));
    }

    [Fact]
    public async Task Deleting_a_day_template_leaves_rest_days()
    {
        var http = app.SignedIn();
        var (push, pull) = (await AddDayAsync(http, "Push"), await AddDayAsync(http, "Pull"));
        await ChooseAsync(http, 1, push);
        await ChooseAsync(http, 2, pull);
        await ChooseAsync(http, 5, push);

        Assert.Equal(HttpStatusCode.NoContent, (await http.DeleteAsync($"/api/days/{push}")).StatusCode);
        Assert.Equal([(2, pull)], await WeekAsync(http));
        Assert.Equal(HttpStatusCode.NotFound, await ChooseAsync(http, 2, push));
        Assert.Equal([(2, pull)], await WeekAsync(http));
    }

    [Fact]
    public async Task People_only_reach_their_own_week_and_day_templates()
    {
        var (ada, grace) = (app.SignedIn(), app.SignedIn());
        var (push, pull) = (await AddDayAsync(ada, "Push"), await AddDayAsync(grace, "Pull"));
        await ChooseAsync(ada, 1, push);

        Assert.Equal(HttpStatusCode.NotFound, await ChooseAsync(grace, 1, push));
        Assert.Empty(await WeekAsync(grace));
        Assert.Equal(HttpStatusCode.NoContent, await ChooseAsync(grace, 1, pull));
        Assert.Equal(HttpStatusCode.NoContent, (await grace.DeleteAsync(await grace.DayAddressAsync(1))).StatusCode);

        // Not through the address of someone else's week either.
        var monday = await ada.DayAddressAsync(1);
        Assert.Equal(HttpStatusCode.NotFound, (await grace.PutAsJsonAsync(monday, new { dayId = pull })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await grace.DeleteAsync(monday)).StatusCode);
        Assert.Equal([(1, push)], await WeekAsync(ada));
    }

    [Fact]
    public async Task Choices_that_make_no_sense_are_refused()
    {
        var http = app.SignedIn();
        var push = await AddDayAsync(http, "Push");

        Assert.Equal(HttpStatusCode.NotFound, await ChooseAsync(http, 0, push));
        Assert.Equal(HttpStatusCode.NotFound, await ChooseAsync(http, 8, push));
        Assert.Equal(HttpStatusCode.NotFound, await ChooseAsync(http, 1, Guid.CreateVersion7()));
        Assert.Equal(HttpStatusCode.BadRequest, await ChooseAsync(http, 1, null));
        Assert.Empty(await WeekAsync(http));
    }

    [Fact]
    public async Task Someone_who_is_not_signed_in_reaches_nothing()
    {
        var (http, week) = (app.SignedOut(), $"{Programs.Address}/weeks/{Guid.CreateVersion7()}");
        HttpResponseMessage[] responses =
        [
            await http.GetAsync(Programs.Address),
            await http.GetAsync(week),
            await http.GetAsync(SavedProgramTests.Address),
            await http.PostAsJsonAsync(SavedProgramTests.Address, new { name = "Cut" }),
            await http.PutAsJsonAsync($"{SavedProgramTests.Address}/{Guid.CreateVersion7()}", new { name = "Cut" }),
            await http.PutAsJsonAsync($"{SavedProgramTests.Address}/{Guid.CreateVersion7()}/current", new { WeekTests.Today }),
            await http.DeleteAsync($"{SavedProgramTests.Address}/{Guid.CreateVersion7()}"),
            await http.PutAsJsonAsync($"{week}/1", new JsonObject { ["dayId"] = Guid.CreateVersion7() }),
            await http.DeleteAsync($"{week}/1"),
            await http.DeleteAsync($"{week}?today={WeekTests.Today:O}"),
            await http.PostAsJsonAsync($"{Programs.Address}/weeks", new { programId = Guid.CreateVersion7(), WeekTests.Today }),
            await http.PutAsJsonAsync($"{Programs.Address}/current", new { weekId = Guid.CreateVersion7(), WeekTests.Today }),
        ];
        Assert.All(responses, response => Assert.False(response.IsSuccessStatusCode));
    }

    [Theory]
    [InlineData("/program")]
    [InlineData("/program/019b6a3e-7c00-7000-8000-000000000001")]
    [InlineData("/program/019b6a3e-7c00-7000-8000-000000000001/monday")]
    [InlineData("/program/019b6a3e-7c00-7000-8000-000000000001/delete")]
    [InlineData("/programs")]
    [InlineData("/programs/new")]
    [InlineData("/programs/019b6a3e-7c00-7000-8000-000000000001/edit")]
    [InlineData("/programs/019b6a3e-7c00-7000-8000-000000000001/delete")]
    public async Task Every_page_has_an_address(string address) =>
        Assert.Equal(HttpStatusCode.OK, (await app.SignedOut().GetAsync(address)).StatusCode);
}
