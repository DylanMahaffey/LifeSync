using System.ComponentModel.DataAnnotations;
using System.Data;
using System.Security.Claims;
using LifeSync;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Workouts.Data;

namespace Workouts;

/// <summary>
/// Suggests what to change in the current program, from the workouts that were logged in its last finished round. A round
/// is every week of the program once. Progression has the rules. Nothing is changed until the person does it.
/// </summary>
public static class SuggestionEndpoints
{
    public static void MapSuggestions(this IEndpointRouteBuilder app)
    {
        var suggestions = app.MapGroup("/api/program/suggestions").RequireAuthorization();
        suggestions.MapGet("/", GetAsync);

        // Other sites can't send these with someone's cookie: they only accept JSON.
        suggestions.MapPut("/", TurnOnOrOffAsync);
        suggestions.MapPut("/seen", SetSeenAsync);
    }

    private static async Task<Ok<SuggestionsDetails>> GetAsync(
        [CloseToNow] DateOnly today, ClaimsPrincipal user, WorkoutsDbContext db, CancellationToken cancellationToken)
    {
        // Every query sees the same moment, also when the person changes their program in between.
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken);
        var ownerId = user.GetId();
        var person = await db.People.AsNoTracking().SingleAsync(person => person.Id == ownerId, cancellationToken);
        if (person.HidesSuggestions)
        {
            return TypedResults.Ok(new SuggestionsDetails(false, false, null, []));
        }

        var program = await ProgramEndpoints.WithContents(ProgramEndpoints.Own(db, user).Where(program => program.IsCurrent))
            .SingleAsync(cancellationToken);
        if (await Rounds.FindLastAsync(db, person, program.Weeks.Count, today, cancellationToken) is not { } round)
        {
            return TypedResults.Ok(new SuggestionsDetails(true, false, null, []));
        }

        // Also a whole round before it, but nothing that was logged for another program.
        var from = Rounds.Latest(round.Start.AddDays(-7 * program.Weeks.Count), person.LogsCountFrom);
        var logged = await db.Workouts.AsNoTracking()
            .Where(workout => workout.OwnerId == ownerId && workout.IsFinished && workout.Date >= from && workout.Date < round.End)
            .Include(workout => workout.Movements).ToListAsync(cancellationToken);
        var logs = logged.SelectMany(workout => workout.Movements.Select(movement => (workout.Date, Logged: movement)))
            .ToLookup(log => log.Logged.MovementId);
        var templates = await ProgramEndpoints.LoadTemplatesAsync(db, ownerId, cancellationToken);

        Suggestion? Suggest(PlannedMovement? planned) => planned is null ? null : Progression.Suggest(
            planned, [.. logs[planned.MovementId].Where(log => Progression.IsFor(planned, log.Logged))], round.Start);

        List<DaySuggestions> suggested = [.. program.Weeks.SelectMany(week => ProgramEndpoints.DaysOf(week, templates)
            .Select(day => new DaySuggestions(week.Id, day.Weekday, day.DayId, [.. day.Movements.Select(Suggest)])))
            .Where(day => day.Movements.Any(movement => movement is not null))];
        return TypedResults.Ok(new SuggestionsDetails(
            true, suggested.Count > 0 && !(person.SeenRoundEnd >= round.End), round.End, suggested));
    }

    private static async Task<Ok<SuggestionsInput>> TurnOnOrOffAsync(
        SuggestionsInput input, ClaimsPrincipal user, WorkoutsDbContext db, CancellationToken cancellationToken)
    {
        var ownerId = user.GetId();
        var hides = !input.IsOn!.Value;
        await db.People.Where(person => person.Id == ownerId)
            .ExecuteUpdateAsync(person => person.SetProperty(p => p.HidesSuggestions, hides), cancellationToken);
        return TypedResults.Ok(input);
    }

    /// <summary>
    /// Remembers that the person knows about the suggestions of a round, so that the start page doesn't announce them again.
    /// A page that was left open can still send an older round, which changes nothing.
    /// </summary>
    private static async Task<NoContent> SetSeenAsync(
        SeenInput input, ClaimsPrincipal user, WorkoutsDbContext db, CancellationToken cancellationToken)
    {
        var ownerId = user.GetId();
        await db.People.Where(person => person.Id == ownerId && !(person.SeenRoundEnd >= input.RoundEnd))
            .ExecuteUpdateAsync(person => person.SetProperty(p => p.SeenRoundEnd, input.RoundEnd), cancellationToken);
        return TypedResults.NoContent();
    }
}

/// <summary>Whether someone wants suggestions.</summary>
public sealed record SuggestionsInput([Required] bool? IsOn);

/// <summary>
/// The end of the round that the message was about, as it was in the answer with the suggestions. A finished round never
/// ends in the future, and storing such a date would hide the messages about later rounds.
/// </summary>
public sealed record SeenInput([Required, NotInFuture] DateOnly? RoundEnd);

/// <summary>
/// Only has the days with something to change. They are new until the person has seen them. The end of the round that they
/// are about is null without such a round.
/// </summary>
public sealed record SuggestionsDetails(bool IsOn, bool IsNew, DateOnly? RoundEnd, IReadOnlyList<DaySuggestions> Days);

/// <summary>The suggestions are in the order of the movements in the day template. Null when there is nothing to suggest.</summary>
public sealed record DaySuggestions(Guid WeekId, int Weekday, Guid DayId, IReadOnlyList<Suggestion?> Movements);
