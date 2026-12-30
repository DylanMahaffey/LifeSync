using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;

namespace Workouts.Tests;

public class DayTests(WorkoutsFactory app) : IClassFixture<WorkoutsFactory>
{
    private const string Address = Days.Address;

    private static JsonObject Day(string? title, params string?[] movements) =>
        new() { ["title"] = title, ["movements"] = new JsonArray([.. movements.Select(name => (JsonNode?)name)]) };

    /// <summary>Saves a new day, and returns its address.</summary>
    private static async Task<string> AddAsync(HttpClient http, JsonObject day)
    {
        var response = await http.SendDayAsync(day);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var saved = (await response.Content.ReadFromJsonAsync<SavedDay>())!;
        Assert.Equal(7, saved.Id.Version);
        Assert.Equal($"{Address}/{saved.Id}", response.Headers.Location!.OriginalString);
        return $"{Address}/{saved.Id}";
    }

    private static async Task<DayDetails> GetAsync(HttpClient http, string address) =>
        (await http.GetFromJsonAsync<DayDetails>(address))!;

    private static async Task<HttpStatusCode> EditAsync(HttpClient http, string address, DateTime? opened, JsonObject? day) =>
        (await http.PutAsJsonAsync(address, new JsonObject { ["updatedAtUtc"] = opened, ["day"] = day })).StatusCode;

    private static async Task<string[]> MovementsAsync(HttpClient http) =>
        [.. (await http.GetFromJsonAsync<string[]>("/api/movements"))!.Order(StringComparer.Ordinal)];

    [Fact]
    public async Task A_day_comes_back_as_it_was_saved()
    {
        var http = app.SignedIn();
        var day = await GetAsync(http, await AddAsync(http, Day(" Push A ", "Pushups", " My own machine ", "Dips", "Pushups")));

        Assert.Equal("Push A", day.Title);
        Assert.Equal(["Pushups", "My own machine", "Dips", "Pushups"], day.Movements);
    }

    [Fact]
    public async Task Adding_a_day_again_replaces_it()
    {
        var http = app.SignedIn();
        var id = Guid.CreateVersion7();
        var added = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => http.SendDayAsync(Day("Psuh", "Dips"), id)));
        Assert.All(added, response => Assert.Equal(HttpStatusCode.Created, response.StatusCode));

        Assert.Equal(HttpStatusCode.Created, (await http.SendDayAsync(Day("Push", "Dips", "Flyes"), id)).StatusCode);
        var day = Assert.Single((await http.GetFromJsonAsync<List<DayDetails>>(Address))!);
        Assert.Equal((id, "Push"), (day.Id, day.Title));
        Assert.Equal(["Dips", "Flyes"], day.Movements);

        // Someone else can't replace it.
        var other = app.SignedIn();
        Assert.Equal(HttpStatusCode.Conflict, (await other.SendDayAsync(Day("Mine", "Rows"), id)).StatusCode);
        Assert.Empty((await other.GetFromJsonAsync<List<DayDetails>>(Address))!);
        Assert.Equal("Push", (await GetAsync(http, $"{Address}/{id}")).Title);
        Assert.Equal(HttpStatusCode.BadRequest, (await http.SendDayAsync(Day("Push", "Dips"), Guid.NewGuid())).StatusCode);
    }

    [Fact]
    public async Task Days_are_listed_in_the_order_they_were_added()
    {
        var http = app.SignedIn();
        foreach (var title in new[] { "Push", "Legs", "Arms" })
        {
            await AddAsync(http, Day(title, "Dips"));
        }

        var days = await http.GetFromJsonAsync<List<DayDetails>>(Address);
        Assert.Equal(["Push", "Legs", "Arms"], days!.Select(day => day.Title));
        Assert.All(days!, day => Assert.Equal(["Dips"], day.Movements));
    }

    [Fact]
    public async Task A_movement_is_saved_once_with_its_newest_spelling()
    {
        var http = app.SignedIn();
        var first = await AddAsync(http, Day("Legs", "bulgarian split squat", "Leg Press"));
        await AddAsync(http, Day("More legs", "Bulgarian Split Squat", "BULGARIAN SPLIT SQUAT"));

        Assert.Equal(["Bulgarian Split Squat", "Leg Press"], await MovementsAsync(http));
        Assert.Equal(["Bulgarian Split Squat", "Leg Press"], (await GetAsync(http, first)).Movements);
    }

    [Fact]
    public async Task Edits_replace_the_day_unless_it_was_changed_since_it_was_opened()
    {
        var http = app.SignedIn();
        var address = await AddAsync(http, Day("Push", "Dips", "Pushups"));
        var opened = await GetAsync(http, address);

        Assert.Equal(HttpStatusCode.OK, await EditAsync(http, address, opened.UpdatedAtUtc, Day("Push A", "Pushups", "Flyes")));
        Assert.Equal(HttpStatusCode.Conflict, await EditAsync(http, address, opened.UpdatedAtUtc, Day("Push B", "Rows")));

        var edited = await GetAsync(http, address);
        Assert.Equal("Push A", edited.Title);
        Assert.Equal(["Pushups", "Flyes"], edited.Movements);
        Assert.Equal(["Dips", "Flyes", "Pushups"], await MovementsAsync(http)); // Without the one from the refused edit.
    }

    [Fact]
    public async Task A_deleted_day_is_gone_but_its_movements_are_still_suggested()
    {
        var http = app.SignedIn();
        var address = await AddAsync(http, Day("Push", "Dips"));
        var opened = await GetAsync(http, address);

        Assert.Equal(HttpStatusCode.NoContent, (await http.DeleteAsync(address)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await http.GetAsync(address)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await http.DeleteAsync(address)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, await EditAsync(http, address, opened.UpdatedAtUtc, Day("Push", "Dips")));
        Assert.Equal(["Dips"], await MovementsAsync(http));
    }

    [Fact]
    public async Task People_only_reach_their_own_days_and_movements()
    {
        var (ada, grace) = (app.SignedIn(), app.SignedIn());
        var address = await AddAsync(ada, Day("Push", "Dips"));
        var opened = await GetAsync(ada, address);
        await AddAsync(grace, Day("Pull", "dips"));

        Assert.Equal(HttpStatusCode.NotFound, (await grace.GetAsync(address)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, await EditAsync(grace, address, opened.UpdatedAtUtc, Day("Mine", "Rows")));
        Assert.Equal(HttpStatusCode.NotFound, (await grace.DeleteAsync(address)).StatusCode);
        Assert.Equal(["Pull"], (await grace.GetFromJsonAsync<List<DayDetails>>(Address))!.Select(day => day.Title));
        Assert.Equal(["dips"], await MovementsAsync(grace));
        Assert.Equal(["Dips"], (await GetAsync(ada, address)).Movements);
    }

    [Fact]
    public async Task Someone_who_is_not_signed_in_reaches_nothing()
    {
        var http = app.SignedOut();
        var address = $"{Address}/{Guid.CreateVersion7()}";
        HttpResponseMessage[] responses =
        [
            await http.GetAsync(Address),
            await http.GetAsync(address),
            await http.GetAsync("/api/movements"),
            await http.SendDayAsync(Day("Push", "Dips")),
            await http.PutAsJsonAsync(address, new JsonObject()),
            await http.DeleteAsync(address),
        ];
        Assert.All(responses, response => Assert.False(response.IsSuccessStatusCode));
    }

    public static TheoryData<string?, string?[]> Refused => new()
    {
        { null, ["Dips"] },
        { "  ", ["Dips"] },
        { new('x', 101), ["Dips"] },
        { "Push", [] },
        { "Push", ["Dips", null] },
        { "Push", ["Dips", " "] },
        { "Push", [new('x', 101)] },
        { "Push", [.. Enumerable.Repeat("Dips", 101)] },
    };

    [Theory]
    [MemberData(nameof(Refused))]
    public async Task Days_that_break_the_rules_are_refused(string? title, string?[] movements)
    {
        var http = app.SignedIn();
        Assert.Equal(HttpStatusCode.BadRequest, (await http.SendDayAsync(Day(title, movements))).StatusCode);

        var address = await AddAsync(http, Day("Push", "Dips"));
        var opened = await GetAsync(http, address);
        Assert.Equal(HttpStatusCode.BadRequest, await EditAsync(http, address, opened.UpdatedAtUtc, Day(title, movements)));
        Assert.Equal(HttpStatusCode.BadRequest, await EditAsync(http, address, null, Day("Push", "Dips")));
        Assert.Equal(HttpStatusCode.BadRequest, await EditAsync(http, address, opened.UpdatedAtUtc, null));
    }

    [Fact]
    public async Task The_largest_day_that_the_rules_allow_is_saved()
    {
        var http = app.SignedIn();
        string[] movements = [.. Enumerable.Range(100, 100).Select(number => $"{number}{new string('é', 97)}")];
        Assert.Equal(movements, (await GetAsync(http, await AddAsync(http, Day(new('é', 100), movements)))).Movements);
    }

    [Theory]
    [InlineData("/days/new")]
    [InlineData("/days/1/edit")]
    [InlineData("/days/1/delete")]
    public async Task Each_page_has_an_address(string address) =>
        Assert.Equal(HttpStatusCode.OK, (await app.SignedOut().GetAsync(address)).StatusCode);
}
