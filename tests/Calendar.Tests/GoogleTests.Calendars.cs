using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Calendar.Tests;

/// <summary>Choosing which Google calendars show.</summary>
public sealed partial class GoogleTests
{
    private const string Calendars = "/api/google/calendars";
    private const string Family = "family#1@group.calendar.google.com";
    private const string Bob = "bob@example.com";

    /// <summary>Lists the main calendar, one of a family, Bob's and a hidden one. Each has an event with its own ID as the title.</summary>
    private void AnswerCalendars(string? missing = null) => AnswerEvents(address =>
    {
        if (address.Contains("/calendarList?", StringComparison.Ordinal))
        {
            return OtherServers.Json($$"""
                { "items": [
                    { "id": "{{Bob}}", "summary": "{{Bob}}", "summaryOverride": "Bob" },
                    { "id": "{{Family}}", "summary": "Family" },
                    { "id": "hidden@example.com", "summary": "Hidden", "hidden": true },
                    { "id": "ada@example.com", "summary": "Zoe", "primary": true }
                ] }
                """);
        }

        var id = Uri.UnescapeDataString(new Uri(address).AbsolutePath.Split('/')[4]);
        return id == missing ? new HttpResponseMessage(HttpStatusCode.NotFound) : OtherServers.Json($$"""
            { "items": [{ "summary": "{{id}}", "start": { "date": "2026-12-28" }, "end": { "date": "2026-12-29" } }] }
            """);
    });

    /// <summary>Chooses calendars on a page that was just opened.</summary>
    private static async Task<HttpResponseMessage> ChooseAsync(HttpClient http, params string[] ids) =>
        await ChooseAsync(http, await ReadChosenAsync(http), ids);

    private static Task<HttpResponseMessage> ChooseAsync(HttpClient http, string[] previousIds, string[] ids) =>
        http.PutAsJsonAsync(Calendars, new { ids, previousIds }, Cancellation);

    /// <summary>Empty when the calendars can't be read.</summary>
    private static async Task<string[]> ReadChosenAsync(HttpClient http)
    {
        var response = await http.GetAsync(Calendars, Cancellation);
        return response.IsSuccessStatusCode
            ? (await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation)).GetProperty("chosenIds").Deserialize<string[]>()!
            : [];
    }

    private static async Task<string> ReadRefusalAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        return await response.Content.ReadAsStringAsync(Cancellation);
    }

    /// <summary>The names of the calendars, with a star after those that show.</summary>
    private static async Task<List<string>> NamesAsync(HttpClient http)
    {
        var chosen = await ReadChosenAsync(http);
        return [.. (await http.GetFromJsonAsync<JsonElement>(Calendars, Cancellation)).GetProperty("calendars").EnumerateArray()
            .Select(calendar => calendar.GetProperty("name").GetString() + (chosen.Contains(calendar.GetProperty("id").GetString()) ? "*" : ""))];
    }

    private static async Task<List<string?>> TitlesAsync(HttpClient http) =>
        [.. (await EventsAsync(http)).GetProperty("events").EnumerateArray().Select(found => found.GetProperty("title").GetString())];

    [Fact]
    public async Task Only_the_main_calendar_shows_until_someone_chooses_others()
    {
        AnswerCalendars();
        var (http, other) = (_app.SignedIn(), _app.SignedIn());
        await ConnectAsync(http);
        await ConnectAsync(other);
        Assert.Equal(["Zoe*", "Bob", "Family"], await NamesAsync(http));
        Assert.Equal(["primary"], await TitlesAsync(http));

        Assert.Equal(HttpStatusCode.OK, (await ChooseAsync(http, Family, Bob, Bob)).StatusCode);
        Assert.Equal(["Zoe", "Bob*", "Family*"], await NamesAsync(http));
        Assert.Equal([Family, Bob], await TitlesAsync(http));
        Assert.Equal(["primary"], await TitlesAsync(other));
    }

    [Fact]
    public async Task Someone_can_choose_no_calendars()
    {
        AnswerCalendars();
        var http = _app.SignedIn();
        await ConnectAsync(http);
        Assert.Equal(HttpStatusCode.OK, (await ChooseAsync(http)).StatusCode);
        Assert.Empty(await TitlesAsync(http));
        Assert.Equal("Connected", await StatusAsync(http));
    }

    [Fact]
    public async Task A_hidden_calendar_is_only_listed_while_it_is_chosen()
    {
        AnswerCalendars();
        var http = _app.SignedIn();
        await ConnectAsync(http);
        await ChooseAsync(http, "hidden@example.com");
        Assert.Equal(["Zoe", "Bob", "Family", "Hidden*"], await NamesAsync(http));
    }

    [Fact]
    public async Task Only_calendars_that_Google_lists_can_be_chosen()
    {
        AnswerCalendars();
        var http = _app.SignedIn();
        Assert.Contains("no longer read", await ReadRefusalAsync(await ChooseAsync(http, "primary")), StringComparison.Ordinal);
        await ConnectAsync(http);
        foreach (var id in new[] { "..", "someone-else@example.com", "", null! })
        {
            Assert.Contains("have changed", await ReadRefusalAsync(await ChooseAsync(http, "primary", id)), StringComparison.Ordinal);
        }

        Assert.Equal(["Zoe*", "Bob", "Family"], await NamesAsync(http));
    }

    [Fact]
    public async Task At_most_20_calendars_can_be_chosen()
    {
        var ids = Enumerable.Range(1, 21).Select(number => $"{number}@example.com").ToArray();
        AnswerEvents(_ => OtherServers.Json(JsonSerializer.Serialize(new { items = ids.Select(id => new { id }) })));
        var http = _app.SignedIn();
        await ConnectAsync(http);
        Assert.Contains("at most 20", await ReadRefusalAsync(await ChooseAsync(http, ids)), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.OK, (await ChooseAsync(http, ids[1..])).StatusCode);
    }

    [Fact]
    public async Task The_week_says_when_a_chosen_calendar_is_gone_and_still_shows_the_others()
    {
        AnswerCalendars();
        var http = _app.SignedIn();
        await ConnectAsync(http);
        await ChooseAsync(http, "primary", Bob);
        Assert.False((await EventsAsync(http)).GetProperty("isIncomplete").GetBoolean());
        AnswerCalendars(missing: Bob);
        Assert.True((await EventsAsync(http)).GetProperty("isIncomplete").GetBoolean());
        Assert.Equal(["primary"], await TitlesAsync(http));
    }

    [Fact]
    public async Task The_choice_stays_when_access_expires_and_goes_when_someone_disconnects()
    {
        AnswerCalendars();
        var http = _app.SignedIn();
        await ConnectAsync(http);
        await ChooseAsync(http, Bob);

        _app.Others.Google = _ => InvalidGrant();
        Assert.Contains("\"Expired\"", await http.GetStringAsync(Calendars, Cancellation), StringComparison.Ordinal);
        Assert.Contains("no longer read", await ReadRefusalAsync(await ChooseAsync(http, "primary")), StringComparison.Ordinal);
        var begun = await BeginAsync(http);
        Assert.Equal("/google?failed", await ComeBackAsync(http, begun, "error=access_denied"));
        begun = await BeginAsync(http);
        AnswerCalendars();
        await ComeBackAsync(http, begun);
        Assert.Equal([Bob], await TitlesAsync(http));

        await DisconnectAsync(http);
        Assert.Contains("\"NotConnected\"", await http.GetStringAsync(Calendars, Cancellation), StringComparison.Ordinal);
        await ConnectAsync(http);
        Assert.Equal(["primary"], await TitlesAsync(http));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_choice_is_not_saved_for_a_connection_that_changed_meanwhile(bool isReplaced)
    {
        var http = _app.SignedIn();
        await ConnectAsync(http);
        AnswerEvents(_ =>
        {
            AskDatabaseAsync(db => isReplaced
                ? db.GoogleConnections.ExecuteUpdateAsync(set => set.SetProperty(stored => stored.EncryptedRefreshToken, "newer"), Cancellation)
                : db.GoogleConnections.ExecuteDeleteAsync(Cancellation)).GetAwaiter().GetResult();
            return OtherServers.Json("""{ "items": [{ "id": "ada@example.com", "primary": true }] }""");
        });
        Assert.Equal(HttpStatusCode.Conflict, (await ChooseAsync(http, ["primary"], [])).StatusCode);
    }

    [Fact]
    public async Task A_choice_does_not_undo_the_one_of_another_tab()
    {
        AnswerCalendars();
        var http = _app.SignedIn();
        await ConnectAsync(http);
        Assert.Equal(HttpStatusCode.OK, (await ChooseAsync(http, ["primary"], ["primary", Family])).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await ChooseAsync(http, ["primary"], ["primary", Family])).StatusCode); // The answer got lost.
        Assert.Equal(HttpStatusCode.Conflict, (await ChooseAsync(http, ["primary"], ["primary", Bob])).StatusCode);
        Assert.Equal(["Zoe*", "Bob", "Family*"], await NamesAsync(http));
    }

    [Fact]
    public async Task Google_is_asked_for_hidden_calendars_too_but_not_for_those_without_details()
    {
        var http = _app.SignedIn();
        await ConnectAsync(http);
        await http.GetAsync(Calendars, Cancellation);
        var (address, token, _) = _app.Others.Requests[^1];
        Assert.StartsWith("https://www.googleapis.com/calendar/v3/users/me/calendarList?", address, StringComparison.Ordinal);
        Assert.Equal("Bearer google-access", token);
        var asked = QueryHelpers.ParseQuery(new Uri(address).Query);
        Assert.Equal(("reader", "true"), (asked["minAccessRole"].ToString(), asked["showHidden"].ToString()));
    }

    [Fact]
    public async Task No_calendar_gets_into_the_log()
    {
        AnswerCalendars();
        using var log = new CapturedLog();
        using var app = _app.WithWebHostBuilder(builder => builder.ConfigureLogging(logging => logging.AddProvider(log)));
        var http = app.CreateClient(new() { BaseAddress = new Uri("https://app.test"), AllowAutoRedirect = false });
        http.DefaultRequestHeaders.Add("Cookie", _app.SignedIn().DefaultRequestHeaders.GetValues("Cookie"));
        await ConnectAsync(http);
        await ChooseAsync(http, Bob);
        Assert.Equal([Bob], await TitlesAsync(http));
        Assert.NotEmpty(log.Lines);
        Assert.DoesNotContain(log.Lines, line => line.Contains("bob", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Remembers what the app logs.</summary>
    private sealed class CapturedLog : ILoggerProvider, ILogger
    {
        public ConcurrentQueue<string> Lines { get; } = [];

        public ILogger CreateLogger(string categoryName) => this;

        public void Dispose()
        {
        }

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Lines.Enqueue(formatter(state, exception));
    }

    [Theory]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    [InlineData(HttpStatusCode.NotFound)]
    public async Task Problems_at_Google_change_nothing(HttpStatusCode problem)
    {
        var http = _app.SignedIn();
        await ConnectAsync(http);
        AnswerEvents(_ => new HttpResponseMessage(problem));
        Assert.Equal(HttpStatusCode.BadGateway, (await http.GetAsync(Calendars, Cancellation)).StatusCode);
        Assert.Equal(HttpStatusCode.BadGateway, (await ChooseAsync(http)).StatusCode);
        AnswerCalendars();
        Assert.Equal(["Zoe*", "Bob", "Family"], await NamesAsync(http));
    }
}
