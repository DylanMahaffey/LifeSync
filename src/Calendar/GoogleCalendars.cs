using System.Security.Claims;
using Calendar.Data;
using LifeSync;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Calendar;

/// <summary>Lets someone choose which of their Google calendars show in the week, including those that others share with them.</summary>
public static class GoogleCalendars
{
    private const string Path = "/api/google/calendars";

    /// <summary>The most that can show, because each one is another request for every week. GoogleCalendars.tsx has the same limit.</summary>
    private const int Most = 20;

    public static void MapGoogleCalendars(this IEndpointRouteBuilder app)
    {
        app.MapGet(Path, GetAsync).RequireAuthorization();

        // Other sites can't send this with someone's cookie: it only accepts JSON.
        app.MapPut(Path, ChooseAsync).RequireAuthorization();
    }

    /// <summary>"Bad gateway" means that Google can't be reached or used now.</summary>
    private static async Task<Results<Ok<CalendarChoices>, StatusCodeHttpResult>> GetAsync(
        ClaimsPrincipal user, CalendarDbContext db, IServiceProvider services, IAuthenticationSchemeProvider schemes,
        ILogger<Program> log, CancellationToken cancellationToken)
    {
        if (await schemes.GetSchemeAsync(GoogleEndpoints.Google) is null)
        {
            return TypedResults.Ok(new CalendarChoices(GoogleStatus.NotAvailable, [], []));
        }

        if (await db.FindGoogleConnectionAsync(user.GetId(), cancellationToken) is not { } connection)
        {
            return TypedResults.Ok(new CalendarChoices(GoogleStatus.NotConnected, [], []));
        }

        try
        {
            if (await ReadAsync(services, connection, cancellationToken) is not { } found)
            {
                return TypedResults.Ok(new CalendarChoices(GoogleStatus.Expired, [], []));
            }

            var choices = found
                .Where(calendar => !calendar.Hidden || connection.CalendarIds.Contains(IdOf(calendar)))
                .Select(calendar => new CalendarChoice(IdOf(calendar), calendar.SummaryOverride ?? calendar.Summary, calendar.Primary))
                .OrderByDescending(choice => choice.IsMain).ThenBy(choice => choice.Name, StringComparer.InvariantCultureIgnoreCase);
            return TypedResults.Ok(new CalendarChoices(GoogleStatus.Connected, [.. choices], connection.CalendarIds));
        }
        catch (Exception failure) when (GoogleApi.IsProblem(failure, cancellationToken))
        {
            log.LogWarning(failure, "The list of calendars can't be read from Google.");
            return TypedResults.StatusCode(StatusCodes.Status502BadGateway);
        }
    }

    /// <summary>
    /// Replaces which calendars show. Choosing none is fine. Only calendars that Google lists for the person are stored.
    /// "Conflict" means that another tab chose others, disconnected, or connected again.
    /// </summary>
    private static async Task<Results<Ok<ChosenCalendars>, ValidationProblem, Conflict, StatusCodeHttpResult>> ChooseAsync(
        CalendarsInput input, ClaimsPrincipal user, CalendarDbContext db, IServiceProvider services,
        IAuthenticationSchemeProvider schemes, ILogger<Program> log, CancellationToken cancellationToken)
    {
        string[] chosen = [.. (input.Ids ?? []).Distinct()];
        if (chosen.Length > Most)
        {
            return Refuse($"Choose at most {Most} calendars.");
        }

        var personId = user.GetId();
        var connection = await db.FindGoogleConnectionAsync(personId, cancellationToken);
        try
        {
            if (connection is null || await schemes.GetSchemeAsync(GoogleEndpoints.Google) is null
                || await ReadAsync(services, connection, cancellationToken) is not { } found)
            {
                return Refuse("LifeSync can no longer read your Google Calendar. Reload the page, and connect it again.");
            }

            if (chosen.Except(found.Select(IdOf)).Any())
            {
                return Refuse("Your calendars at Google have changed. Reload the page, and choose again.");
            }
        }
        catch (Exception failure) when (GoogleApi.IsProblem(failure, cancellationToken))
        {
            log.LogWarning(failure, "The chosen calendars can't be checked at Google.");
            return TypedResults.StatusCode(StatusCodes.Status502BadGateway);
        }

        string[] previous = [.. input.PreviousIds ?? []];
        var changed = await db.GoogleConnections
            .Where(stored => stored.PersonId == personId && stored.EncryptedRefreshToken == connection.EncryptedRefreshToken
                && (stored.CalendarIds == previous || stored.CalendarIds == chosen)) // The same choice again is fine.
            .ExecuteUpdateAsync(set => set.SetProperty(stored => stored.CalendarIds, chosen), cancellationToken);
        return changed == 0 ? TypedResults.Conflict() : TypedResults.Ok(new ChosenCalendars(chosen));
    }

    private static ValidationProblem Refuse(string reason) =>
        TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["calendars"] = [reason] });

    /// <summary>The calendars of which the person can see the events, also those they hid at Google. Null when the access no longer works.</summary>
    private static async Task<List<CalendarItem>?> ReadAsync(
        IServiceProvider services, GoogleConnection connection, CancellationToken cancellationToken)
    {
        if (await GoogleApi.FindAccessTokenAsync(services, connection.EncryptedRefreshToken, cancellationToken) is not { } token)
        {
            return null;
        }

        var query = new Dictionary<string, string?>
        {
            ["minAccessRole"] = "reader",
            ["showHidden"] = "true", // A chosen one still shows in the week after the person hides it at Google.
            ["maxResults"] = "250",
            ["fields"] = "nextPageToken,items(id,summary,summaryOverride,primary,hidden)",
        };
        return await GoogleApi.ReadListAsync<CalendarItem>(services, token, "users/me/calendarList", query, cancellationToken)
            ?? throw new HttpRequestException("Google can't find the list of calendars.");
    }

    /// <summary>The ID of the main calendar is the person's email address, which doesn't have to be stored.</summary>
    private static string IdOf(CalendarItem calendar) => calendar.Primary ? GoogleConnection.MainCalendar : calendar.Id;
}

/// <summary>
/// The calendars to choose from, with the main one first, and the IDs of those that show in the week. Google can have stopped
/// listing one of these. Both are empty unless the person is connected.
/// </summary>
public sealed record CalendarChoices(GoogleStatus Status, IReadOnlyList<CalendarChoice> Calendars, IReadOnlyList<string> ChosenIds);

/// <summary>A calendar with the name that the person gave it, or else its own. Null when it has none.</summary>
public sealed record CalendarChoice(string Id, string? Name, bool IsMain);

/// <summary>The IDs of the calendars to show in the week.</summary>
public sealed record ChosenCalendars(IReadOnlyList<string> Ids);

/// <summary>The IDs of the calendars to show in the week, and of those that showed when the person began to choose.</summary>
public sealed record CalendarsInput(IReadOnlyList<string>? Ids, IReadOnlyList<string>? PreviousIds);

/// <summary>What Google says about a calendar.</summary>
public sealed record CalendarItem(string Id, string? Summary, string? SummaryOverride, bool Primary, bool Hidden);
