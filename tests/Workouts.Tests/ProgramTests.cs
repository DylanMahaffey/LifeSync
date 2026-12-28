using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;

namespace Workouts.Tests;

public class ProgramTests(WorkoutsFactory app) : IClassFixture<WorkoutsFactory>
{
    private const string Address = "/api/program";

    private static async Task<Guid> AddDayAsync(HttpClient http, string title)
    {
        var response = await http.PostAsJsonAsync("/api/days", new JsonObject { ["title"] = title, ["movements"] = new JsonArray("Dips") });
        return (await response.Content.ReadFromJsonAsync<SavedDay>())!.Id;
    }

    private static async Task<HttpStatusCode> ChooseAsync(HttpClient http, int weekday, Guid? dayId) =>
        (await http.PutAsJsonAsync($"{Address}/{weekday}", new { dayId })).StatusCode;

    private static async Task<List<(int Weekday, Guid DayId)>> WeekAsync(HttpClient http) =>
        [.. (await http.GetFromJsonAsync<ProgramDetails>(Address))!.Days.Select(day => (day.Weekday, day.DayId))];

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

        Assert.Equal(HttpStatusCode.NoContent, (await http.DeleteAsync($"{Address}/1")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await http.DeleteAsync($"{Address}/1")).StatusCode); // Already one.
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
        Assert.Equal(HttpStatusCode.NoContent, (await grace.DeleteAsync($"{Address}/1")).StatusCode);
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
        var http = app.SignedOut();
        HttpResponseMessage[] responses =
        [
            await http.GetAsync(Address),
            await http.PutAsJsonAsync($"{Address}/1", new JsonObject { ["dayId"] = Guid.CreateVersion7() }),
            await http.DeleteAsync($"{Address}/1"),
        ];
        Assert.All(responses, response => Assert.False(response.IsSuccessStatusCode));
    }

    [Fact]
    public async Task The_program_page_has_an_address() =>
        Assert.Equal(HttpStatusCode.OK, (await app.SignedOut().GetAsync("/program")).StatusCode);
}
