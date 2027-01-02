using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Calendar.Data;
using LifeSync;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OAuth;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;

namespace Calendar;

/// <summary>Reads the events of someone's main Google calendar. They are asked for each time, and never stored.</summary>
public static partial class GoogleEvents
{
    /// <summary>Where the page asks for them.</summary>
    public const string Path = "/api/google/events";

    private const string Address = "https://www.googleapis.com/calendar/v3/calendars/primary/events";
    private const int MostPages = 10; // Google can spread even a few events over several.

    public static void MapGoogleEvents(this IEndpointRouteBuilder app) =>
        app.MapGet(Path, GetAsync).RequireAuthorization();

    /// <summary>
    /// The events of the seven days from a date on, in the time zone where the person is, such as "Europe/Amsterdam".
    /// "Bad gateway" means that Google can't be reached or used now.
    /// </summary>
    private static async Task<Results<Ok<GoogleWeek>, BadRequest, StatusCodeHttpResult>> GetAsync(
        DateOnly from, string zone, ClaimsPrincipal user, CalendarDbContext db, IServiceProvider services,
        IAuthenticationSchemeProvider schemes, ILogger<Program> log, CancellationToken cancellationToken)
    {
        // Years that the week can be counted in. The page offers fewer. On Linux, .NET opens the file with the name of the
        // time zone, so the name can't be a path to another file. Google only knows the names that browsers use too.
        if (from.Year is < 2000 or > 2100 || zone.Length > 64 || !ZoneName().IsMatch(zone) || !TimeZoneInfo.TryFindSystemTimeZoneById(zone, out var place) || !place.HasIanaId)
        {
            return TypedResults.BadRequest();
        }

        if (await schemes.GetSchemeAsync(GoogleEndpoints.Google) is null)
        {
            return TypedResults.Ok(new GoogleWeek(GoogleStatus.NotAvailable, []));
        }

        var encrypted = await db.FindGoogleTokenAsync(user.GetId(), cancellationToken);
        if (encrypted is null)
        {
            return TypedResults.Ok(new GoogleWeek(GoogleStatus.NotConnected, []));
        }

        try
        {
            var events = await FindAccessTokenAsync(services, encrypted, cancellationToken) is { } token
                ? await ReadAsync(services, token, from, place, cancellationToken)
                : null;
            return TypedResults.Ok(events is null
                ? new GoogleWeek(GoogleStatus.Expired, [])
                : new GoogleWeek(GoogleStatus.Connected, events));
        }
        catch (Exception failure) when (!cancellationToken.IsCancellationRequested
            && failure is HttpRequestException or OperationCanceledException or JsonException)
        {
            log.LogWarning(failure, "The events can't be read from Google.");
            return TypedResults.StatusCode(StatusCodes.Status502BadGateway);
        }
    }

    /// <summary>
    /// A token to read events with, which lasts an hour. Null when the stored access no longer works, for example because the
    /// person removed it at Google.
    /// </summary>
    /// <exception cref="HttpRequestException">Google can't be reached, or has a problem.</exception>
    /// <exception cref="JsonException">Google's answer can't be read.</exception>
    public static async Task<string?> FindAccessTokenAsync(
        IServiceProvider services, string encryptedRefreshToken, CancellationToken cancellationToken)
    {
        string refreshToken;
        try
        {
            refreshToken = GoogleEndpoints.Protector(services).Unprotect(encryptedRefreshToken);
        }
        catch (CryptographicException)
        {
            return null; // The keys are lost.
        }

        var google = services.GetRequiredService<IOptionsMonitor<OAuthOptions>>().Get(GoogleEndpoints.Google);
        using var form = new FormUrlEncodedContent(
        [
            new("grant_type", "refresh_token"),
            new("refresh_token", refreshToken),
            new("client_id", google.ClientId),
            new("client_secret", google.ClientSecret),
        ]);
        using var http = services.GetRequiredService<IHttpClientFactory>().CreateClient(GoogleEndpoints.Google);
        using var response = await http.PostAsync(new Uri(google.TokenEndpoint), form, cancellationToken);
        if (response.StatusCode == HttpStatusCode.BadRequest)
        {
            var problem = (await response.Content.ReadFromJsonAsync<TokenAnswer>(cancellationToken))?.Error;
            return problem == "invalid_grant" ? null : throw new HttpRequestException($"Google refused to refresh: {problem}.");
        }

        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<TokenAnswer>(cancellationToken))?.AccessToken
            ?? throw new HttpRequestException("Google's answer has no token.");
    }

    private static async Task<List<GoogleEvent>> ReadAsync(
        IServiceProvider services, string token, DateOnly from, TimeZoneInfo place, CancellationToken cancellationToken)
    {
        using var http = services.GetRequiredService<IHttpClientFactory>().CreateClient(GoogleEndpoints.Google);
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var week = QueryHelpers.AddQueryString(Address, new Dictionary<string, string?>
        {
            ["timeMin"] = WriteMidnight(from, place),
            ["timeMax"] = WriteMidnight(from.AddDays(7), place),
            ["timeZone"] = place.Id,
            ["singleEvents"] = "true", // Each time of an event that repeats.
            ["orderBy"] = "startTime",
            ["maxResults"] = "2500",
            ["maxAttendees"] = "1", // Only the person, and nobody else who is invited.
            ["fields"] = "nextPageToken,items(summary,htmlLink,eventType,start,end,attendees(self,responseStatus))",
        });

        var events = new List<GoogleEvent>();
        string? page = null;
        for (var pages = 0; pages < MostPages; pages++)
        {
            var address = page is null ? week : QueryHelpers.AddQueryString(week, "pageToken", page);
            using var response = await http.GetAsync(new Uri(address), cancellationToken);
            response.EnsureSuccessStatusCode(); // Also for "unauthorized": the token is new, so connecting again wouldn't help.
            var answer = await response.Content.ReadFromJsonAsync<EventsAnswer>(cancellationToken);
            events.AddRange((answer?.Items ?? []).Where(IsShown).Select(item => Describe(item, place)).OfType<GoogleEvent>());
            page = answer?.NextPageToken;
            if (string.IsNullOrEmpty(page))
            {
                return events;
            }
        }

        throw new HttpRequestException($"Google's answer has more than {MostPages} pages.");
    }

    [GeneratedRegex("^[A-Za-z][A-Za-z0-9_+-]*(/[A-Za-z0-9_+-]+)*\\z", RegexOptions.NonBacktracking)]
    private static partial Regex ZoneName();

    private static string WriteMidnight(DateOnly date, TimeZoneInfo place)
    {
        var midnight = date.ToDateTime(TimeOnly.MinValue);
        return new DateTimeOffset(midnight, place.GetUtcOffset(midnight)).ToString("yyyy-MM-dd'T'HH:mm:sszzz", CultureInfo.InvariantCulture);
    }

    /// <summary>Leaves out what the person declined, and where they work.</summary>
    private static bool IsShown(EventItem item) =>
        item.EventType != "workingLocation"
        && item.Attendees?.Any(attendee => attendee.Self && attendee.ResponseStatus == "declined") != true;

    /// <summary>Null for an event without a start or an end, which Google shouldn't send.</summary>
    private static GoogleEvent? Describe(EventItem item, TimeZoneInfo place)
    {
        var url = Uri.TryCreate(item.HtmlLink, UriKind.Absolute, out var link) && link.Scheme == Uri.UriSchemeHttps
            && (link.Host == "google.com" || link.Host.EndsWith(".google.com", StringComparison.Ordinal)) ? link.AbsoluteUri : null;
        if (item is { Start.Date: { } firstDate, End.Date: { } dayAfter })
        {
            return new GoogleEvent(item.Summary, url, firstDate, null, dayAfter.AddDays(-1), null);
        }

        if (item is not { Start.DateTime: { } startsAt, End.DateTime: { } endsAt })
        {
            return null;
        }

        var (start, end) = (TimeZoneInfo.ConvertTime(startsAt, place).DateTime, TimeZoneInfo.ConvertTime(endsAt, place).DateTime);
        var last = end > start && end.TimeOfDay == TimeSpan.Zero ? end.AddDays(-1) : end; // Midnight still belongs to the day before.
        return last != end && start.TimeOfDay == TimeSpan.Zero
            ? new GoogleEvent(item.Summary, url, DateOnly.FromDateTime(start), null, DateOnly.FromDateTime(last), null)
            : new GoogleEvent(item.Summary, url, DateOnly.FromDateTime(start), TimeOnly.FromDateTime(start),
                DateOnly.FromDateTime(last), TimeOnly.FromDateTime(end));
    }
}

[JsonConverter(typeof(JsonStringEnumConverter<GoogleStatus>))]
public enum GoogleStatus
{
    /// <summary>This server has no settings for Google.</summary>
    NotAvailable,
    NotConnected,

    /// <summary>The person connected, but the access no longer works.</summary>
    Expired,
    Connected,
}

public sealed record GoogleWeek(GoogleStatus Status, IReadOnlyList<GoogleEvent> Events);

/// <summary>An event with the dates and times where the person is.</summary>
/// <param name="Title">Null when it has none.</param>
/// <param name="Url">Its page at Google.</param>
/// <param name="FirstDate">The day it starts on.</param>
/// <param name="StartTime">Null when it lasts whole days. Then there is no end time either.</param>
/// <param name="LastDate">The last day it is on. For an event until midnight, that is the day before.</param>
/// <param name="EndTime">The time it ends on the last day. Zero means the midnight after it.</param>
public sealed record GoogleEvent(string? Title, string? Url, DateOnly FirstDate, TimeOnly? StartTime, DateOnly LastDate, TimeOnly? EndTime);

/// <summary>What Google answers when it is asked for a token.</summary>
public sealed record TokenAnswer([property: JsonPropertyName("access_token")] string? AccessToken, string? Error);

/// <summary>What Google answers when it is asked for events.</summary>
public sealed record EventsAnswer(string? NextPageToken, IReadOnlyList<EventItem>? Items);

public sealed record EventItem(
    string? Summary, string? HtmlLink, string? EventType, EventMoment? Start, EventMoment? End, IReadOnlyList<EventAttendee>? Attendees);

/// <summary>A date for an event of whole days, and a time for any other.</summary>
public sealed record EventMoment(DateOnly? Date, DateTimeOffset? DateTime);

public sealed record EventAttendee(bool Self, string? ResponseStatus);
