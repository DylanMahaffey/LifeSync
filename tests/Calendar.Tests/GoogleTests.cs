using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using Calendar.Data;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Calendar.Tests;

/// <summary>Each test has its own factory, because it changes what Google answers.</summary>
public sealed class GoogleTests : IDisposable
{
    private const string TokenAddress = "https://oauth2.googleapis.com/token";
    private const string RevokeAddress = "https://oauth2.googleapis.com/revoke";
    private const string ReadEvents = "https://www.googleapis.com/auth/calendar.events.readonly";

    private readonly CalendarFactory _app = new();

    public GoogleTests() => _app.Others.Google = address =>
        address == TokenAddress ? Tokens() : new HttpResponseMessage(HttpStatusCode.OK);

    public void Dispose() => _app.Dispose();

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private static HttpResponseMessage Tokens(string scope = ReadEvents, string refreshToken = "google-refresh") => OtherServers.Json(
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
    public async Task Google_is_only_asked_for_the_right_to_read_events_and_to_keep_it()
    {
        var (google, _) = await BeginAsync(_app.SignedIn());
        Assert.Equal("accounts.google.com", google.Host);
        var asked = QueryHelpers.ParseQuery(google.Query);
        Assert.Equal(ReadEvents, asked["scope"]);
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
    [InlineData(ReadEvents, "")]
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
    public async Task Access_that_can_no_longer_be_read_can_still_be_deleted()
    {
        var id = Guid.CreateVersion7();
        var encrypted = new EphemeralDataProtectionProvider().CreateProtector("lost").Protect("google-refresh");
        await AskDatabaseAsync(async db =>
        {
            await db.SaveGoogleConnectionAsync(id, encrypted, Cancellation);
            return true;
        });
        Assert.False(await DisconnectAsync(SignedInAs(id)));
        Assert.False((await StateAsync(SignedInAs(id))).IsConnected);
    }

    [Fact]
    public async Task Someone_who_is_signed_out_can_do_nothing()
    {
        var http = _app.SignedOut();
        Assert.Equal(HttpStatusCode.Unauthorized, (await http.GetAsync("/api/google", Cancellation)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await http.DeleteAsync("/api/google", Cancellation)).StatusCode);
        var response = await http.PostAsync("/google/connect", null, Cancellation);
        Assert.Equal("/google", response.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task Without_settings_for_Google_nobody_can_connect()
    {
        using var app = _app.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Google:ClientId", "");
            builder.UseSetting("Google:ClientSecret", "");
        });
        var http = app.CreateClient(new() { BaseAddress = new Uri("https://app.test"), AllowAutoRedirect = false });
        http.DefaultRequestHeaders.Add("Cookie", _app.SignedIn().DefaultRequestHeaders.GetValues("Cookie"));
        Assert.Equal(new GoogleState(IsAvailable: false, IsConnected: false), await StateAsync(http));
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
