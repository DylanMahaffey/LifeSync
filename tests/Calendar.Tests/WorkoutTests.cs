using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.WebUtilities;

namespace Calendar.Tests;

/// <summary>Each test has its own factory, because it changes what the other servers answer.</summary>
public sealed class WorkoutTests : IDisposable
{
    private const string Address = "/api/workouts?from=2026-12-28&today=2026-12-31";
    private const string Asked = $"{CalendarFactory.WorkoutsUrl}api/sessions?from=2026-12-28&today=2026-12-31";

    private readonly CalendarFactory _app = new();

    public WorkoutTests()
    {
        _app.Others.Login = () => NewTokens("1");
        _app.Others.Workouts = () => OtherServers.Json("""[{ "date": "2026-12-28" }]""");
    }

    public void Dispose() => _app.Dispose();

    private static HttpResponseMessage NewTokens(string number, int seconds = 900) => OtherServers.Json(
        $$"""{ "access_token": "access-{{number}}", "refresh_token": "refresh-{{number}}", "expires_in": {{seconds}}, "token_type": "Bearer" }""");

    /// <summary>Asks for the week, and follows one redirect with its new cookie.</summary>
    private static async Task<HttpResponseMessage> AskAsync(HttpClient http)
    {
        var response = await http.GetAsync(Address, TestContext.Current.CancellationToken);
        if (response.StatusCode != HttpStatusCode.Found)
        {
            return response;
        }

        Assert.Equal(Address, response.Headers.Location?.OriginalString);
        KeepCookies(http, response);
        return await http.GetAsync(Address, TestContext.Current.CancellationToken);
    }

    /// <summary>Uses the cookies of an answer from now on, as a browser does.</summary>
    private static void KeepCookies(HttpClient http, HttpResponseMessage response)
    {
        http.DefaultRequestHeaders.Remove("Cookie");
        http.DefaultRequestHeaders.Add("Cookie", string.Join("; ", response.Headers.GetValues("Set-Cookie").Select(cookie => cookie.Split(';')[0])));
    }

    private string[] RefreshTokensUsed() => [.. _app.Others.Requests.Where(request => request.Address == OtherServers.TokenAddress)
        .Select(request => QueryHelpers.ParseQuery(request.Content)["refresh_token"].ToString())];

    [Fact]
    public async Task The_week_comes_from_the_workout_app_with_a_token_for_it()
    {
        var response = await AskAsync(_app.SignedInWith(("refresh_token", "refresh-0")));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var answer = await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
        Assert.Equal(CalendarFactory.WorkoutsUrl, answer.GetProperty("url").GetString());
        Assert.Equal("2026-12-28", answer.GetProperty("days")[0].GetProperty("date").GetString());

        Assert.Equal(
            "grant_type=refresh_token&refresh_token=refresh-0&scope=workouts-api&client_id=test-app&client_secret=test-client-secret",
            _app.Others.Requests[0].Content);
        Assert.Equal((Asked, "Bearer access-1", ""), _app.Others.Requests[1]);
    }

    [Fact]
    public async Task A_token_is_used_until_shortly_before_it_expires()
    {
        var http = _app.SignedInWith(("refresh_token", "refresh-0"), ("id_token", "kept-for-signing-out"));
        await AskAsync(http);
        var again = await AskAsync(http);
        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
        Assert.False(again.Headers.Contains("Set-Cookie"));
        Assert.Equal(["refresh-0"], RefreshTokensUsed());
        Assert.Equal("Bearer access-1", _app.Others.Requests[^1].Token);
    }

    [Fact]
    public async Task The_browser_gets_the_new_cookie_before_the_workout_app_is_asked()
    {
        var response = await _app.SignedInWith(("refresh_token", "refresh-0")).GetAsync(Address, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Found, response.StatusCode);
        Assert.True(response.Headers.Contains("Set-Cookie"));
        Assert.Equal(OtherServers.TokenAddress, Assert.Single(_app.Others.Requests).Address);
    }

    [Fact]
    public async Task A_token_that_is_about_to_expire_is_replaced()
    {
        var http = _app.SignedInWith(("refresh_token", "refresh-0"), ("workouts-api", "access-0"),
            ("workouts-api_expires_at", DateTimeOffset.UtcNow.AddSeconds(30).ToString("O")));
        Assert.Equal(HttpStatusCode.OK, (await AskAsync(http)).StatusCode);
        Assert.Equal(["refresh-0"], RefreshTokensUsed());
        Assert.Equal("Bearer access-1", _app.Others.Requests[^1].Token);
    }

    [Theory]
    [InlineData(30)]
    [InlineData(119)]
    public async Task Tokens_that_expire_too_soon_do_not_send_the_browser_around_in_circles(int seconds)
    {
        _app.Others.Login = () => NewTokens("1", seconds);
        var http = _app.SignedInWith(("refresh_token", "refresh-0"));
        Assert.Equal(HttpStatusCode.BadGateway, (await http.GetAsync(Address, TestContext.Current.CancellationToken)).StatusCode);
        Assert.Equal(["refresh-0"], RefreshTokensUsed());
    }

    [Fact]
    public async Task The_newest_refresh_token_is_kept_when_the_tokens_expire_too_soon()
    {
        _app.Others.Login = () => NewTokens("1", seconds: 30);
        var http = _app.SignedInWith(("refresh_token", "refresh-0"));
        KeepCookies(http, await http.GetAsync(Address, TestContext.Current.CancellationToken));

        _app.Others.Login = () => NewTokens("2");
        Assert.Equal(HttpStatusCode.OK, (await AskAsync(http)).StatusCode);
        Assert.Equal("refresh-1", RefreshTokensUsed()[^1]);
        Assert.Equal("Bearer access-2", _app.Others.Requests[^1].Token);
    }

    [Fact]
    public async Task The_reason_why_the_workout_app_refuses_a_date_is_passed_on()
    {
        const string reason = """{"errors":{"today":["Check the date on your device."]}}""";
        _app.Others.Workouts = () => OtherServers.Json(reason, HttpStatusCode.BadRequest);
        var response = await AskAsync(_app.SignedInWith(("refresh_token", "refresh-0")));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(reason, await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Someone_whose_refresh_token_is_missing_or_cancelled_has_to_sign_in_again()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await AskAsync(_app.SignedOut())).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await AskAsync(_app.SignedIn())).StatusCode);
        Assert.Empty(_app.Others.Requests);

        _app.Others.Login = () => OtherServers.Json("""{ "error": "invalid_grant" }""", HttpStatusCode.BadRequest);
        Assert.Equal(HttpStatusCode.Unauthorized, (await AskAsync(_app.SignedInWith(("refresh_token", "refresh-0")))).StatusCode);
        Assert.Equal(["refresh-0", "refresh-0", "refresh-0"], RefreshTokensUsed());
        Assert.Equal(3, _app.Others.Requests.Count); // So it never asked the workout app.
    }

    [Fact]
    public async Task A_refresh_that_another_tab_got_in_the_way_of_is_tried_again()
    {
        _app.Others.Login = () =>
        {
            _app.Others.Login = () => NewTokens("1");
            return OtherServers.Json("""{ "error": "invalid_grant" }""", HttpStatusCode.BadRequest);
        };
        Assert.Equal(HttpStatusCode.OK, (await AskAsync(_app.SignedInWith(("refresh_token", "refresh-0")))).StatusCode);
        Assert.Equal(["refresh-0", "refresh-0"], RefreshTokensUsed());
    }

    [Fact]
    public async Task Problems_of_the_other_servers_do_not_look_like_being_signed_out()
    {
        var http = _app.SignedInWith(("refresh_token", "refresh-0"));
        List<Func<HttpResponseMessage>> problems =
        [
            () => new(HttpStatusCode.ServiceUnavailable),
            () => OtherServers.Json("""{ "error": "invalid_client" }""", HttpStatusCode.Unauthorized),
            () => throw new HttpRequestException("Nothing answers."),
            () => throw new TaskCanceledException("Too slow."),
        ];
        foreach (var problem in problems.Concat(
        [
            () => OtherServers.Json("""{ "error": "invalid_scope" }""", HttpStatusCode.BadRequest),
            () => OtherServers.Json("<html>"),
            () => OtherServers.Json("""{ "refresh_token": "refresh-1", "expires_in": 900 }"""),
            () => OtherServers.Json("""{ "access_token": "access-1", "expires_in": 900 }"""),
            () => OtherServers.Json("""{ "access_token": "access-1", "refresh_token": "refresh-1" }"""),
            () => OtherServers.Json("""{ "access_token": "access-1", "refresh_token": "refresh-1", "expires_in": "soon" }"""),
        ]))
        {
            _app.Others.Login = problem;
            Assert.Equal(HttpStatusCode.BadGateway, (await AskAsync(http)).StatusCode);
        }

        _app.Others.Login = () => NewTokens("1");
        foreach (var problem in problems.Append(() => OtherServers.Json("<html>")))
        {
            _app.Others.Workouts = problem;
            Assert.Equal(HttpStatusCode.BadGateway, (await AskAsync(http)).StatusCode);
        }
    }

    [Theory]
    [InlineData("/api/workouts")]
    [InlineData("/api/workouts?from=2026-12-28&today=2026-12-31%26from=2000-01-01")]
    public async Task Only_dates_are_passed_on(string address)
    {
        var response = await _app.SignedInWith(("refresh_token", "refresh-0")).GetAsync(address, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(_app.Others.Requests);
    }

    [Fact]
    public async Task Signing_in_asks_for_the_right_to_read_workouts()
    {
        var response = await _app.SignedOut().GetAsync("/sign-in", TestContext.Current.CancellationToken);
        var scope = QueryHelpers.ParseQuery(response.Headers.Location!.Query)["scope"].ToString().Split(' ');
        Assert.Contains("offline_access", scope);
        Assert.Contains("workouts-api", scope);
    }
}
