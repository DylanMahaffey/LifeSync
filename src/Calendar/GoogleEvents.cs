using System.Globalization;
using System.Security.Claims;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Calendar.Data;
using LifeSync;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Calendar;

/// <summary>Reads the events of the Google calendars that someone chose. They are asked for each time, and never stored.</summary>
public static partial class GoogleEvents
{
    public static void MapGoogleEvents(this IEndpointRouteBuilder app) =>
        app.MapGet("/api/google/events", GetAsync).RequireAuthorization();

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

        if (await db.FindGoogleConnectionAsync(user.GetId(), cancellationToken) is not { } connection)
        {
            return TypedResults.Ok(new GoogleWeek(GoogleStatus.NotConnected, []));
        }

        try
        {
            if (await GoogleApi.FindAccessTokenAsync(services, connection.EncryptedRefreshToken, cancellationToken) is not { } token)
            {
                return TypedResults.Ok(new GoogleWeek(GoogleStatus.Expired, []));
            }

            var calendars = await Task.WhenAll(
                connection.CalendarIds.Select(id => ReadAsync(services, token, id, from, place, cancellationToken)));
            return TypedResults.Ok(new GoogleWeek(
                GoogleStatus.Connected, [.. calendars.SelectMany(events => events ?? [])], calendars.Any(events => events is null)));
        }
        catch (Exception failure) when (GoogleApi.IsProblem(failure, cancellationToken))
        {
            log.LogWarning(failure, "The events can't be read from Google.");
            return TypedResults.StatusCode(StatusCodes.Status502BadGateway);
        }
    }

    /// <summary>The events of one calendar. Null when Google can't find it, or no longer lets the person see it.</summary>
    private static async Task<IEnumerable<GoogleEvent>?> ReadAsync(
        IServiceProvider services, string token, string calendarId, DateOnly from, TimeZoneInfo place, CancellationToken cancellationToken)
    {
        var week = new Dictionary<string, string?>
        {
            ["timeMin"] = WriteMidnight(from, place),
            ["timeMax"] = WriteMidnight(from.AddDays(7), place),
            ["timeZone"] = place.Id,
            ["singleEvents"] = "true", // Each time of an event that repeats.
            ["orderBy"] = "startTime",
            ["maxResults"] = "2500",
            ["maxAttendees"] = "1", // Only the person, and nobody else who is invited.
            ["fields"] = "nextPageToken,items(summary,htmlLink,eventType,start,end,attendees(self,responseStatus))",
        };
        var items = await GoogleApi.ReadListAsync<EventItem>(
            services, token, $"calendars/{Uri.EscapeDataString(calendarId)}/events", week, cancellationToken);
        return items?.Where(IsShown).Select(item => Describe(item, place)).OfType<GoogleEvent>();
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

/// <summary>The events of a week. It is incomplete when Google can't find one of the calendars that the person chose.</summary>
public sealed record GoogleWeek(GoogleStatus Status, IReadOnlyList<GoogleEvent> Events, bool IsIncomplete = false);

/// <summary>An event with the dates and times where the person is.</summary>
/// <param name="Title">Null when it has none.</param>
/// <param name="Url">Its page at Google.</param>
/// <param name="FirstDate">The day it starts on.</param>
/// <param name="StartTime">Null when it lasts whole days. Then there is no end time either.</param>
/// <param name="LastDate">The last day it is on. For an event until midnight, that is the day before.</param>
/// <param name="EndTime">The time it ends on the last day. Zero means the midnight after it.</param>
public sealed record GoogleEvent(string? Title, string? Url, DateOnly FirstDate, TimeOnly? StartTime, DateOnly LastDate, TimeOnly? EndTime);

/// <summary>What Google says about an event.</summary>
public sealed record EventItem(
    string? Summary, string? HtmlLink, string? EventType, EventMoment? Start, EventMoment? End, IReadOnlyList<EventAttendee>? Attendees);

/// <summary>A date for an event of whole days, and a time for any other.</summary>
public sealed record EventMoment(DateOnly? Date, DateTimeOffset? DateTime);

public sealed record EventAttendee(bool Self, string? ResponseStatus);
