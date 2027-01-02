using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json;
using Calendar.Data;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Calendar.Tests;

/// <summary>Each test has its own factory, because it changes what Google answers.</summary>
public sealed partial class GoogleTests : IDisposable
{
    private const string TokenAddress = "https://oauth2.googleapis.com/token";
    private const string RevokeAddress = "https://oauth2.googleapis.com/revoke";
    private const string ReadEvents = "https://www.googleapis.com/auth/calendar.events.readonly";
    private const string ReadCalendars = "https://www.googleapis.com/auth/calendar.calendarlist.readonly";

    private readonly CalendarFactory _app = new();

    public GoogleTests() => AnswerEvents(_ => OtherServers.Json("{}"));

    /// <summary>Gives tokens, withdraws them, and answers other questions with this, such as for events.</summary>
    private void AnswerEvents(Func<string, HttpResponseMessage> events) => _app.Others.Google = address =>
        address == TokenAddress ? Tokens() : address == RevokeAddress ? new HttpResponseMessage(HttpStatusCode.OK) : events(address);

    public void Dispose() => _app.Dispose();

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private static HttpResponseMessage Tokens(string scope = $"{ReadEvents} {ReadCalendars}", string refreshToken = "google-refresh") => OtherServers.Json(
        $$"""{ "access_token": "google-access", "refresh_token": "{{refreshToken}}", "expires_in": 3599, "scope": "{{scope}}", "token_type": "Bearer" }""");

    private HttpClient SignedInAs(Guid id) => _app.SignedInAs(new Claim("sub", id.ToString()), new Claim("preferred_username", "ada"));

    private static async Task<GoogleState> StateAsync(HttpClient http) => (await http.GetFromJsonAsync<GoogleState>("/api/google", Cancellation))!;

    /// <summary>Begins to connect, and returns what Google is asked, and the cookies that the browser brings back from there.</summary>
    private static async Task<(Uri Google, string Cookies)> BeginAsync(HttpClient http)
    {
        var response = await http.PostAsync("/google/connect", null, Cancellation);
        Assert.Equal(HttpStatusCode.Found, response.StatusCode);
        return (response.Headers.Location!, string.Join("; ", response.Headers.GetValues("Set-Cookie").Select(cookie => cookie.Split(';')[0])));
    }

    /// <summary>Comes back from Google, and returns the address that the browser is sent to.</summary>
    private static async Task<string?> ComeBackAsync(HttpClient http, (Uri Google, string Cookies) begun, string answer = "code=google-code")
    {
        var state = QueryHelpers.ParseQuery(begun.Google.Query)["state"].ToString();
        using var request = new HttpRequestMessage(HttpMethod.Get, $"/google/callback?{answer}&state={Uri.EscapeDataString(state)}");
        string[] cookies = http.DefaultRequestHeaders.TryGetValues("Cookie", out var own) ? [.. own, begun.Cookies] : [begun.Cookies];
        request.Headers.Add("Cookie", string.Join("; ", cookies));
        var response = await http.SendAsync(request, Cancellation);
        Assert.Equal(HttpStatusCode.Found, response.StatusCode);
        Assert.DoesNotContain(response.Headers.TryGetValues("Set-Cookie", out var changed) ? changed : [],
            cookie => cookie.StartsWith("__Host-calendar", StringComparison.Ordinal)); // Nobody else gets signed in.
        return response.Headers.Location?.OriginalString;
    }

    private static async Task ConnectAsync(HttpClient http) =>
        Assert.Equal("/google", await ComeBackAsync(http, await BeginAsync(http)));

    private static async Task<bool> DisconnectAsync(HttpClient http)
    {
        var response = await http.DeleteAsync("/api/google", Cancellation);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<Disconnected>(Cancellation))!.IsWithdrawn;
    }

    private async Task<T> AskDatabaseAsync<T>(Func<CalendarDbContext, Task<T>> ask)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        return await ask(scope.ServiceProvider.GetRequiredService<CalendarDbContext>());
    }

    [Fact]
    public async Task Google_is_only_asked_for_the_rights_to_read_and_to_keep_them()
    {
        var (google, _) = await BeginAsync(_app.SignedIn());
        Assert.Equal("accounts.google.com", google.Host);
        var asked = QueryHelpers.ParseQuery(google.Query);
        Assert.Equal($"{ReadEvents} {ReadCalendars}", asked["scope"]);
        Assert.Equal("offline", asked["access_type"]);
        Assert.Equal("consent", asked["prompt"]);
        Assert.Equal("S256", asked["code_challenge_method"]);
        Assert.Equal("google-id", asked["client_id"]);
        Assert.Equal("https://app.test/google/callback", asked["redirect_uri"]);
    }

    [Fact]
    public async Task Someone_can_connect_and_only_they_are_connected()
    {
        var http = _app.SignedIn();
        Assert.Equal(new GoogleState(IsAvailable: true, IsConnected: false), await StateAsync(http));
        await ConnectAsync(http);
        Assert.Equal(new GoogleState(IsAvailable: true, IsConnected: true), await StateAsync(http));
        Assert.False((await StateAsync(_app.SignedIn())).IsConnected);
    }

    [Fact]
    public async Task The_access_is_stored_encrypted()
    {
        await ConnectAsync(_app.SignedIn());
        var stored = await AskDatabaseAsync(db => db.GoogleConnections.SingleAsync(Cancellation));
        Assert.DoesNotContain("google-refresh", stored.EncryptedRefreshToken, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Someone_who_is_connected_has_to_disconnect_first()
    {
        var http = _app.SignedIn();
        await ConnectAsync(http);
        Assert.Equal("/google", (await http.PostAsync("/google/connect", null, Cancellation)).Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task The_last_of_two_connections_at_the_same_time_is_kept()
    {
        var http = _app.SignedIn();
        var (first, second) = (await BeginAsync(http), await BeginAsync(http));
        await ComeBackAsync(http, first);
        _app.Others.Google = address => address == TokenAddress ? Tokens(refreshToken: "google-newer") : new HttpResponseMessage(HttpStatusCode.OK);
        await ComeBackAsync(http, second);
        Assert.Equal(1, await AskDatabaseAsync(db => db.GoogleConnections.CountAsync(Cancellation)));
        Assert.True(await DisconnectAsync(http));
        Assert.Equal("token=google-newer", _app.Others.Requests[^1].Content);
    }

    [Fact]
    public async Task Someone_who_does_not_allow_it_is_not_connected()
    {
        var http = _app.SignedIn();
        Assert.Equal("/google?failed", await ComeBackAsync(http, await BeginAsync(http), "error=access_denied"));
        Assert.False((await StateAsync(http)).IsConnected);
        Assert.Empty(_app.Others.Requests);
    }

    [Theory]
    [InlineData("openid", "google-refresh")]
    [InlineData(ReadEvents, "google-refresh")]
    [InlineData(ReadCalendars, "google-refresh")]
    [InlineData($"{ReadEvents} {ReadCalendars}", "")]
    public async Task Too_little_from_Google_is_withdrawn_and_not_a_connection(string scope, string refreshToken)
    {
        _app.Others.Google = address => address == TokenAddress ? Tokens(scope, refreshToken) : new HttpResponseMessage(HttpStatusCode.OK);
        var http = _app.SignedIn();
        Assert.Equal("/google?failed", await ComeBackAsync(http, await BeginAsync(http)));
        Assert.False((await StateAsync(http)).IsConnected);
        Assert.Equal((RevokeAddress, null, "token=google-access"), _app.Others.Requests[^1]);
    }

    [Fact]
    public async Task Problems_at_Google_are_not_a_connection()
    {
        var http = _app.SignedIn();
        foreach (var problem in new Func<HttpResponseMessage>[]
        {
            () => new(HttpStatusCode.ServiceUnavailable),
            () => OtherServers.Json("""{ "error": "invalid_grant" }""", HttpStatusCode.BadRequest),
            () => OtherServers.Json("<html>"),
            () => throw new HttpRequestException("Nothing answers."),
            () => throw new TaskCanceledException("Too slow."),
        })
        {
            _app.Others.Google = _ => problem();
            Assert.Equal("/google?failed", await ComeBackAsync(http, await BeginAsync(http)));
            Assert.False((await StateAsync(http)).IsConnected);
        }
    }

    [Fact]
    public async Task Only_the_person_who_began_can_finish()
    {
        var (ada, bob) = (_app.SignedIn(), _app.SignedIn());
        Assert.Equal("/google?failed", await ComeBackAsync(bob, await BeginAsync(ada)));
        Assert.Equal((RevokeAddress, null, "token=google-access"), _app.Others.Requests[^1]);
        Assert.Equal("/google?failed", await ComeBackAsync(_app.SignedOut(), await BeginAsync(ada)));
        Assert.Equal(0, await AskDatabaseAsync(db => db.GoogleConnections.CountAsync(Cancellation)));
        Assert.Equal("/google", await ComeBackAsync(ada, await BeginAsync(ada)));
    }

    [Fact]
    public async Task Coming_back_without_having_begun_connects_nothing()
    {
        var http = _app.SignedIn();
        var (google, _) = await BeginAsync(_app.SignedIn());
        Assert.Equal("/google?failed", await ComeBackAsync(http, (google, "other=cookie")));
        Assert.Empty(_app.Others.Requests);
    }

    [Fact]
    public async Task Disconnecting_deletes_the_access_and_withdraws_it_at_Google()
    {
        var id = Guid.CreateVersion7();
        var other = _app.SignedIn();
        await ConnectAsync(other);
        await ConnectAsync(SignedInAs(id));
        Assert.True(await DisconnectAsync(SignedInAs(id)));
        Assert.Equal((RevokeAddress, null, "token=google-refresh"), _app.Others.Requests[^1]);
        Assert.False((await StateAsync(SignedInAs(id))).IsConnected);
        Assert.True((await StateAsync(other)).IsConnected);

        var asked = _app.Others.Requests.Count;
        Assert.False(await DisconnectAsync(SignedInAs(id))); // Such as in another tab, which knows what Google said.
        Assert.Equal(asked, _app.Others.Requests.Count);
    }

    [Fact]
    public async Task Access_that_was_already_gone_at_Google_counts_as_withdrawn()
    {
        var http = _app.SignedIn();
        await ConnectAsync(http);
        _app.Others.Google = _ => OtherServers.Json("""{ "error": "invalid_token" }""", HttpStatusCode.BadRequest);
        Assert.True(await DisconnectAsync(http));
    }

    [Fact]
    public async Task The_access_is_deleted_also_when_Google_does_not_withdraw_it()
    {
        var http = _app.SignedIn();
        foreach (var problem in new Func<HttpResponseMessage>[]
        {
            () => new(HttpStatusCode.ServiceUnavailable),
            () => throw new HttpRequestException("Nothing answers."),
            () => throw new TaskCanceledException("Too slow."),
        })
        {
            _app.Others.Google = address => address == TokenAddress ? Tokens() : problem();
            await ConnectAsync(http);
            Assert.False(await DisconnectAsync(http));
            Assert.False((await StateAsync(http)).IsConnected);
        }
    }

    [Fact]
    public async Task Access_that_can_no_longer_be_read_has_expired_and_can_still_be_deleted()
    {
        var id = Guid.CreateVersion7();
        var encrypted = new EphemeralDataProtectionProvider().CreateProtector("lost").Protect("google-refresh");
        await AskDatabaseAsync(async db =>
        {
            await db.SaveGoogleConnectionAsync(id, encrypted, Cancellation);
            return true;
        });
        Assert.Equal("Expired", await StatusAsync(SignedInAs(id)));
        Assert.False(await DisconnectAsync(SignedInAs(id)));
        Assert.False((await StateAsync(SignedInAs(id))).IsConnected);
    }

    [Fact]
    public async Task Someone_whose_access_expired_can_connect_again()
    {
        var http = _app.SignedIn();
        await ConnectAsync(http);
        _app.Others.Google = address => address == TokenAddress ? InvalidGrant() : new HttpResponseMessage(HttpStatusCode.OK);
        var begun = await BeginAsync(http);
        _app.Others.Google = address => address == TokenAddress ? Tokens() : OtherServers.Json("{}");
        Assert.Equal("/google", await ComeBackAsync(http, begun));
        Assert.Equal("Connected", await StatusAsync(http));
    }

    [Fact]
    public async Task A_connection_that_may_still_work_is_kept()
    {
        var http = _app.SignedIn();
        await ConnectAsync(http);
        _app.Others.Google = _ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
        Assert.Equal("/google?unreachable", (await http.PostAsync("/google/connect", null, Cancellation)).Headers.Location?.OriginalString);
        Assert.True((await StateAsync(http)).IsConnected);
    }

    private const string Week = "/api/google/events?from=2026-12-28&zone=Europe/Amsterdam";

    private static HttpResponseMessage InvalidGrant() => OtherServers.Json("""{ "error": "invalid_grant" }""", HttpStatusCode.BadRequest);

    private static async Task<JsonElement> EventsAsync(HttpClient http) => await http.GetFromJsonAsync<JsonElement>(Week, Cancellation);

    private static async Task<string?> StatusAsync(HttpClient http) => (await EventsAsync(http)).GetProperty("status").GetString();

    [Fact]
    public async Task Google_is_asked_for_the_week_where_the_person_is()
    {
        var http = _app.SignedIn();
        await ConnectAsync(http);
        Assert.Equal("Connected", await StatusAsync(http));
        Assert.Equal("grant_type=refresh_token&refresh_token=google-refresh&client_id=google-id&client_secret=google-secret",
            _app.Others.Requests[^2].Content);

        var (address, token, _) = _app.Others.Requests[^1];
        Assert.StartsWith("https://www.googleapis.com/calendar/v3/calendars/primary/events?", address, StringComparison.Ordinal);
        Assert.Equal("Bearer google-access", token);
        var asked = QueryHelpers.ParseQuery(new Uri(address).Query);
        Assert.Equal("2026-12-28T00:00:00+01:00", asked["timeMin"]);
        Assert.Equal("2027-01-04T00:00:00+01:00", asked["timeMax"]);
        Assert.Equal("Europe/Amsterdam", asked["timeZone"]);
        Assert.Equal("true", asked["singleEvents"]);
    }

    [Theory]
    [InlineData("UTC")]
    [InlineData("Etc/UTC")]
    [InlineData("America/New_York")]
    [InlineData("Asia/Calcutta")]
    public async Task Names_of_time_zones_that_browsers_use_are_passed_on(string zone)
    {
        var http = _app.SignedIn();
        await ConnectAsync(http);
        await http.GetAsync($"/api/google/events?from=2026-12-28&zone={zone}", Cancellation);
        Assert.Equal(zone, QueryHelpers.ParseQuery(new Uri(_app.Others.Requests[^1].Address).Query)["timeZone"]);
    }

    [Fact]
    public async Task A_week_in_which_the_clocks_change_starts_and_ends_at_midnight()
    {
        var http = _app.SignedIn();
        await ConnectAsync(http);
        await http.GetAsync("/api/google/events?from=2027-03-22&zone=Europe/Amsterdam", Cancellation);
        var asked = QueryHelpers.ParseQuery(new Uri(_app.Others.Requests[^1].Address).Query);
        Assert.Equal(("2027-03-22T00:00:00+01:00", "2027-03-29T00:00:00+02:00"), (asked["timeMin"].ToString(), asked["timeMax"].ToString()));
    }

    [Theory]
    [InlineData("""{"date":"2026-12-28"}""", """{"date":"2026-12-29"}""", "2026-12-28", null, "2026-12-28", null)]
    [InlineData("""{"date":"2026-12-28"}""", """{"date":"2026-12-31"}""", "2026-12-28", null, "2026-12-30", null)]
    [InlineData("""{"dateTime":"2026-12-28T09:00:00+01:00"}""", """{"dateTime":"2026-12-28T10:00:00+01:00"}""", "2026-12-28", "09:00:00", "2026-12-28", "10:00:00")]
    [InlineData("""{"dateTime":"2026-12-28T20:00:00-05:00"}""", """{"dateTime":"2026-12-29T02:00:00Z"}""", "2026-12-29", "02:00:00", "2026-12-29", "03:00:00")]
    [InlineData("""{"dateTime":"2026-12-28T22:00:00+01:00"}""", """{"dateTime":"2026-12-29T00:00:00+01:00"}""", "2026-12-28", "22:00:00", "2026-12-28", "00:00:00")]
    [InlineData("""{"dateTime":"2026-12-28T00:00:00+01:00"}""", """{"dateTime":"2026-12-30T00:00:00+01:00"}""", "2026-12-28", null, "2026-12-29", null)]
    [InlineData("""{"dateTime":"2026-12-28T00:00:00+01:00"}""", """{"dateTime":"2026-12-28T00:00:00+01:00"}""", "2026-12-28", "00:00:00", "2026-12-28", "00:00:00")]
    public async Task Events_get_the_dates_and_times_where_the_person_is(
        string start, string end, string firstDate, string? startTime, string lastDate, string? endTime)
    {
        AnswerEvents(_ => OtherServers.Json($$"""
            { "items": [{ "summary": "Dentist", "htmlLink": "https://www.google.com/calendar/event?eid=1", "start": {{start}}, "end": {{end}} }] }
            """));
        var http = _app.SignedIn();
        await ConnectAsync(http);
        var found = Assert.Single((await EventsAsync(http)).GetProperty("events").EnumerateArray());
        string? Read(string name) => found.GetProperty(name).GetString();
        Assert.Equal(("Dentist", "https://www.google.com/calendar/event?eid=1"), (Read("title"), Read("url")));
        Assert.Equal((firstDate, startTime, lastDate, endTime), (Read("firstDate"), Read("startTime"), Read("lastDate"), Read("endTime")));
    }

    [Fact]
    public async Task Declined_events_working_locations_and_unsafe_links_are_left_out()
    {
        const string when = """ "start": { "date": "2026-12-28" }, "end": { "date": "2026-12-29" } """;
        AnswerEvents(_ => OtherServers.Json($$"""
            { "items": [
                { "summary": "Declined", "attendees": [{ "self": true, "responseStatus": "declined" }], {{when}} },
                { "summary": "Home", "eventType": "workingLocation", {{when}} },
                { "summary": "Broken" },
                { "summary": "Other declined", "attendees": [{ "responseStatus": "declined" }], "htmlLink": "javascript:alert(1)", {{when}} },
                { "htmlLink": "https://google.com.evil.test/", {{when}} }
            ] }
            """));
        var http = _app.SignedIn();
        await ConnectAsync(http);
        var events = (await EventsAsync(http)).GetProperty("events").EnumerateArray().ToList();
        Assert.Equal(["Other declined", null], events.Select(found => found.GetProperty("title").GetString()));
        Assert.All(events, found => Assert.Equal(JsonValueKind.Null, found.GetProperty("url").ValueKind));
    }

    [Fact]
    public async Task Every_page_of_events_is_read_up_to_a_limit()
    {
        const string item = """{ "summary": "Event", "start": { "date": "2026-12-28" }, "end": { "date": "2026-12-29" } }""";
        var http = _app.SignedIn();
        _app.Others.Google = address => address == TokenAddress ? Tokens() : OtherServers.Json(
            address.Contains("pageToken=second", StringComparison.Ordinal)
                ? $$"""{ "items": [{{item}}] }"""
                : $$"""{ "items": [{{item}}], "nextPageToken": "second" }""");
        await ConnectAsync(http);
        Assert.Equal(2, (await EventsAsync(http)).GetProperty("events").GetArrayLength());

        AnswerEvents(_ => OtherServers.Json("""{ "nextPageToken": "more" }"""));
        Assert.Equal(HttpStatusCode.BadGateway, (await http.GetAsync(Week, Cancellation)).StatusCode);
    }

    [Fact]
    public async Task The_week_knows_who_is_connected_and_whose_access_ended()
    {
        var http = _app.SignedIn();
        Assert.Equal("NotConnected", await StatusAsync(http));
        Assert.Empty(_app.Others.Requests);

        await ConnectAsync(http);
        Assert.Equal("NotConnected", await StatusAsync(_app.SignedIn()));
        _app.Others.Google = _ => InvalidGrant();
        Assert.Equal("Expired", await StatusAsync(http));
    }

    [Fact]
    public async Task Problems_at_Google_do_not_look_like_access_that_ended()
    {
        var http = _app.SignedIn();
        await ConnectAsync(http);
        foreach (var problem in new Func<HttpResponseMessage>[]
        {
            () => new(HttpStatusCode.ServiceUnavailable),
            () => new(HttpStatusCode.Unauthorized),
            () => OtherServers.Json("""{ "error": {} }""", HttpStatusCode.Forbidden),
            () => OtherServers.Json("<html>"),
            () => throw new HttpRequestException("Nothing answers."),
            () => throw new TaskCanceledException("Too slow."),
        })
        {
            AnswerEvents(_ => problem());
            Assert.Equal(HttpStatusCode.BadGateway, (await http.GetAsync(Week, Cancellation)).StatusCode);
            _app.Others.Google = _ => problem();
            Assert.Equal(HttpStatusCode.BadGateway, (await http.GetAsync(Week, Cancellation)).StatusCode);
        }

        _app.Others.Google = _ => OtherServers.Json("""{ "error": "invalid_client" }""", HttpStatusCode.BadRequest);
        Assert.Equal(HttpStatusCode.BadGateway, (await http.GetAsync(Week, Cancellation)).StatusCode);
    }

    [Fact]
    public async Task Requests_that_wait_for_Google_do_not_renew_the_cookie()
    {
        await CheckRenewalAsync(_app.SignedInLongAgo());
        using var app = WithoutSettings(); // The week asks for the events then too.
        await CheckRenewalAsync(CreateClient(app, _app.SignedInLongAgo()));
    }

    /// <summary>A copy of the app that has no settings for Google.</summary>
    private WebApplicationFactory<AppMarker> WithoutSettings() => _app.WithWebHostBuilder(builder =>
    {
        builder.UseSetting("Google:ClientId", "");
        builder.UseSetting("Google:ClientSecret", "");
    });

    /// <summary>The same person in a copy of the app.</summary>
    private static HttpClient CreateClient(WebApplicationFactory<AppMarker> app, HttpClient person)
    {
        var http = app.CreateClient(new() { BaseAddress = new Uri("https://app.test"), AllowAutoRedirect = false });
        http.DefaultRequestHeaders.Add("Cookie", person.DefaultRequestHeaders.GetValues("Cookie"));
        return http;
    }

    private static async Task CheckRenewalAsync(HttpClient http)
    {
        // In this order, because a client can keep the new cookie.
        Assert.False((await http.GetAsync(Week, Cancellation)).Headers.Contains("Set-Cookie"));
        Assert.False((await http.GetAsync(Calendars, Cancellation)).Headers.Contains("Set-Cookie"));
        Assert.True((await http.GetAsync("/api/me", Cancellation)).Headers.Contains("Set-Cookie"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("?from=2026-12-28")]
    [InlineData("?from=2026-12-28&zone=/dev/zero")]
    [InlineData("?from=2026-12-28&zone=Europe/../Europe/Amsterdam")]
    [InlineData("?from=2026-12-28&zone=./Europe/Amsterdam")]
    [InlineData("?from=2026-12-28&zone=Europe//Amsterdam")]
    [InlineData("?from=2026-12-28&zone=aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    [InlineData("?from=2026-12-28&zone=Europe/Amsterdam%0A")]
    [InlineData("?from=2026-12-28&zone=Nowhere")]
    [InlineData("?from=2026-12-28&zone=Eastern%20Standard%20Time")]
    [InlineData("?from=1999-12-27&zone=UTC")]
    [InlineData("?from=9999-12-31&zone=UTC")]
    public async Task Only_dates_and_time_zones_that_Google_knows_are_passed_on(string query)
    {
        var http = _app.SignedIn();
        await ConnectAsync(http);
        var asked = _app.Others.Requests.Count;
        Assert.Equal(HttpStatusCode.BadRequest, (await http.GetAsync($"/api/google/events{query}", Cancellation)).StatusCode);
        Assert.Equal(asked, _app.Others.Requests.Count);
    }

    [Fact]
    public async Task Someone_who_is_signed_out_can_do_nothing()
    {
        var http = _app.SignedOut();
        Assert.Equal(HttpStatusCode.Unauthorized, (await http.GetAsync("/api/google", Cancellation)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await http.GetAsync(Week, Cancellation)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await http.GetAsync(Calendars, Cancellation)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await ChooseAsync(http)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await http.DeleteAsync("/api/google", Cancellation)).StatusCode);
        var response = await http.PostAsync("/google/connect", null, Cancellation);
        Assert.Equal("/google", response.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task Without_settings_for_Google_nobody_can_connect()
    {
        using var app = WithoutSettings();
        var http = CreateClient(app, _app.SignedIn());
        Assert.Equal(new GoogleState(IsAvailable: false, IsConnected: false), await StateAsync(http));
        Assert.Equal("NotAvailable", await StatusAsync(http));

        // Someone connected before the settings were removed.
        var id = Guid.CreateVersion7();
        await AskDatabaseAsync(async db =>
        {
            await db.SaveGoogleConnectionAsync(id, "encrypted", Cancellation);
            return true;
        });
        http.DefaultRequestHeaders.Remove("Cookie");
        http.DefaultRequestHeaders.Add("Cookie", SignedInAs(id).DefaultRequestHeaders.GetValues("Cookie"));
        Assert.Contains("\"NotAvailable\"", await http.GetStringAsync(Calendars, Cancellation), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.BadRequest, (await ChooseAsync(http, "primary")).StatusCode);
        Assert.Equal("/google", (await http.PostAsync("/google/connect", null, Cancellation)).Headers.Location?.OriginalString);
    }

    [Theory]
    [InlineData("Google:ClientId", "", "Google:ClientSecret")]
    [InlineData("Google:ClientSecret", "", "Google:ClientId")]
    public void Half_of_the_settings_for_Google_stops_the_start(string setting, string value, string other)
    {
        using var app = _app.WithWebHostBuilder(builder => builder.UseSetting(setting, value));
        Assert.Contains(other, Assert.Throws<InvalidOperationException>(app.CreateClient).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Outside_development_the_keys_need_a_place()
    {
        using var app = _app.WithWebHostBuilder(builder => builder.UseEnvironment("Production"));
        Assert.Contains("DataProtectionKeysPath", Assert.Throws<InvalidOperationException>(app.CreateClient).Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_page_has_an_address_of_its_own() =>
        Assert.Equal(HttpStatusCode.OK, (await _app.SignedIn().GetAsync("/google", Cancellation)).StatusCode);
}
