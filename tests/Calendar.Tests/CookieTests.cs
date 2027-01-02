using System.Net;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Calendar.Tests;

/// <summary>
/// The sign-in cookie holds tokens that work once. Only storing new ones may write it, or a slower request puts old ones back.
/// </summary>
public sealed class CookieTests : IDisposable
{
    private const string Name = "__Host-calendar";
    private const string Workouts = "/api/workouts?from=2026-12-28&today=2026-12-31";

    private readonly CalendarFactory _app = new();

    public CookieTests()
    {
        _app.Others.Login = () => OtherServers.Json(
            """{ "access_token": "access-1", "refresh_token": "refresh-1", "expires_in": 900, "token_type": "Bearer" }""");
        _app.Others.Workouts = () => OtherServers.Json("[]");
    }

    public void Dispose() => _app.Dispose();

    /// <summary>The sign-in cookie that an answer puts in the browser. Null when it leaves the cookie as it is.</summary>
    private static string? FindCookie(HttpResponseMessage response) =>
        (response.Headers.TryGetValues("Set-Cookie", out var cookies) ? cookies : [])
            .SingleOrDefault(cookie => cookie.StartsWith(Name, StringComparison.Ordinal))?.Split(';')[0][(Name.Length + 1)..];

    [Theory]
    [InlineData("GET", "/api/me", HttpStatusCode.OK)]
    [InlineData("GET", Workouts, HttpStatusCode.OK)]
    [InlineData("GET", "/api/google", HttpStatusCode.OK)]
    [InlineData("GET", "/api/google/calendars", HttpStatusCode.OK)]
    [InlineData("GET", "/api/google/events?from=2026-12-28&zone=Europe/Amsterdam", HttpStatusCode.OK)]
    [InlineData("POST", "/google/connect", HttpStatusCode.Found)]
    public async Task An_old_cookie_is_not_renewed_by_other_requests(string method, string address, HttpStatusCode status)
    {
        var http = _app.SignedInLongAgo(("refresh_token", "refresh-0"), ("workouts-api", "access-0"),
            ("workouts-api_expires_at", DateTimeOffset.UtcNow.AddMinutes(10).ToString("O")));
        using var request = new HttpRequestMessage(new HttpMethod(method), address);
        var response = await http.SendAsync(request, TestContext.Current.CancellationToken);
        Assert.Equal(status, response.StatusCode);
        Assert.Null(FindCookie(response));
    }

    [Fact]
    public async Task New_tokens_make_the_cookie_last_14_days_again()
    {
        var response = await _app.SignedInLongAgo(("refresh_token", "refresh-0")).GetAsync(Workouts, TestContext.Current.CancellationToken);
        var format = _app.Services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>()
            .Get(CookieAuthenticationDefaults.AuthenticationScheme).TicketDataFormat;
        var properties = format.Unprotect(FindCookie(response))!.Properties;
        Assert.Equal("refresh-1", properties.GetTokenValue("refresh_token"));
        Assert.Equal(DateTimeOffset.UtcNow.AddDays(14), properties.ExpiresUtc!.Value, TimeSpan.FromMinutes(5));
    }
}
