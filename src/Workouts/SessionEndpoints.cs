using System.Data;
using System.Security.Claims;
using System.Text.Json.Serialization;
using LifeSync;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Workouts.Data;

namespace Workouts;

/// <summary>Tells other apps, such as the calendar, which workouts someone planned and did. They can't change anything.</summary>
public static class SessionEndpoints
{
    private const int DaysShown = 7;

    public static void MapSessions(this IEndpointRouteBuilder app) =>
        app.MapGet("/api/sessions", ListAsync).RequireAuthorization(ServiceTokens.Policy);

    /// <summary>
    /// The week that starts on a date. It is empty for someone who never signed in to this app. findSessions in
    /// web/src/sessions.ts decides in the same way what is planned on a date, and findMissed in web/src/missed.ts from which
    /// day on the program counts. Change them together.
    /// </summary>
    /// <param name="from">The first day.</param>
    /// <param name="today">The date where the person is, which the server can't know.</param>
    /// <param name="user">Who the token is about.</param>
    /// <param name="db">The database.</param>
    /// <param name="cancellationToken">Stops when the app that asked is gone.</param>
    private static async Task<Ok<List<SessionDay>>> ListAsync(
        [NotTooOld, UpToAYearAhead] DateOnly from, [CloseToNow] DateOnly today,
        ClaimsPrincipal user, WorkoutsDbContext db, CancellationToken cancellationToken)
    {
        // Every query sees the same moment, also when the person switches to another program in between.
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken);
        var ownerId = user.GetId();
        var person = await db.People.AsNoTracking().SingleOrDefaultAsync(person => person.Id == ownerId, cancellationToken);
        if (person is null)
        {
            return TypedResults.Ok(new List<SessionDay>());
        }

        var end = from.AddDays(DaysShown);
        var program = await ProgramEndpoints.Own(db, user).Where(program => program.IsCurrent).AsNoTracking()
            .Include(program => program.Weeks.OrderBy(week => week.Id)).ThenInclude(week => week.Days)
            .SingleAsync(cancellationToken);
        var changes = await db.ChangedDates.Where(changed => changed.ProgramId == program.Id && changed.Date >= from && changed.Date < end)
            .ToDictionaryAsync(changed => changed.Date, changed => changed.DayTemplateId, cancellationToken);
        var titles = await db.Days.Where(day => day.OwnerId == ownerId).ToDictionaryAsync(day => day.Id, day => day.Title, cancellationToken);
        var workouts = (await db.Workouts.Where(workout => workout.OwnerId == ownerId && workout.Date >= from && workout.Date < end)
            .OrderBy(workout => workout.Id).Select(workout => new { workout.Id, workout.Date, workout.Title, workout.IsFinished })
            .ToListAsync(cancellationToken)).ToLookup(workout => workout.Date);

        // The program has no older versions, so it says nothing about the days before the person switched to it. Someone who
        // never switched may have just made theirs, so it only counts from their first workout on.
        var programCountsFrom = person.LogsCountFrom
            ?? await db.Workouts.Where(workout => workout.OwnerId == ownerId).MinAsync(workout => (DateOnly?)workout.Date, cancellationToken)
            ?? today;

        return TypedResults.Ok(Enumerable.Range(0, DaysShown).Select(from.AddDays).Select(Describe).ToList());

        SessionDay Describe(DateOnly date)
        {
            var isBeforeProgram = date < programCountsFrom && date < today; // Never today, which can be before a switch after flying west.
            var logged = workouts[date].Select(workout =>
                new Session(workout.Title, workout.IsFinished ? SessionStatus.Done : SessionStatus.Open, workout.Id)).ToList();
            if (logged.Count == 0 && !isBeforeProgram && FindPlanned(date) is { } dayId)
            {
                logged.Add(new(titles[dayId], SessionStatus.Planned, null));
            }

            return new(date, isBeforeProgram, logged);
        }

        Guid? FindPlanned(DateOnly date) => changes.TryGetValue(date, out var changed)
            ? changed
            : program.Weeks[ProgramEndpoints.FindCurrent(person, program.Weeks.Count, date)].Days
                .Find(day => day.Weekday == ProgramEndpoints.WeekdayOf(date))?.DayTemplateId;
    }
}

[JsonConverter(typeof(JsonStringEnumConverter<SessionStatus>))]
public enum SessionStatus
{
    Planned,

    /// <summary>The person began it, and didn't finish it yet.</summary>
    Open,
    Done,
}

/// <summary>
/// What someone did on a date, or else what they planned. Without sessions it is a rest day, unless it is before their
/// current program counts: then nobody knows what was planned.
/// </summary>
public sealed record SessionDay(DateOnly Date, bool IsBeforeProgram, IReadOnlyList<Session> Sessions);

/// <summary>The ID is the one of the logged workout. A session that is only planned has none.</summary>
public sealed record Session(string Title, SessionStatus Status, Guid? WorkoutId);
