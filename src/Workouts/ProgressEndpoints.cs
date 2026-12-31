using System.Security.Claims;
using LifeSync;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Workouts.Data;

namespace Workouts;

/// <summary>
/// Reads the best set of each time that someone did a movement, from their finished workouts. BestSet has the rule. People
/// only ever reach their own.
/// </summary>
public static class ProgressEndpoints
{
    public static void MapProgress(this IEndpointRouteBuilder app)
    {
        var progress = app.MapGroup("/api/progress").RequireAuthorization();
        progress.MapGet("/", ListAsync);
        progress.MapGet("/{movementId:guid}", GetAsync);
    }

    /// <summary>
    /// Every movement that the person did, with the last time. The newest workout comes first, with its movements in the order
    /// that they were done. So the first one is what the start page shows.
    /// </summary>
    private static async Task<Ok<ProgressList>> ListAsync(
        ClaimsPrincipal user, WorkoutsDbContext db, CancellationToken cancellationToken)
    {
        var ownerId = user.GetId();
        var usesKilograms = await UsesKilogramsAsync(db, ownerId, cancellationToken);
        var found = await (
            from last in WorkoutEndpoints.LastOfEach(db, ownerId)
            join workout in db.Workouts on last.WorkoutId equals workout.Id
            join movement in db.Movements on last.MovementId equals movement.Id
            join logged in db.LoggedMovements.AsNoTracking() // It can be in the same workout more than once.
                on new { last.WorkoutId, last.MovementId } equals new { logged.WorkoutId, logged.MovementId }
            orderby workout.Date descending, workout.Id descending, last.Position, logged.Position
            select new { movement.Id, movement.Name, WorkoutId = workout.Id, workout.Date, logged.Sets }).ToListAsync(cancellationToken);
        return TypedResults.Ok(new ProgressList(usesKilograms, [.. found.GroupBy(logged => logged.Id).Select(movement =>
        {
            var first = movement.First();
            return new MovementProgress(first.Id, first.Name, new(
                first.WorkoutId, first.Date, FindBest(movement.SelectMany(logged => logged.Sets), usesKilograms)));
        })]));
    }

    // Someone else's movement, and one that was never done, look the same as one that doesn't exist.
    private static async Task<Results<Ok<ProgressDetails>, NotFound>> GetAsync(
        Guid movementId, ClaimsPrincipal user, WorkoutsDbContext db, CancellationToken cancellationToken)
    {
        var ownerId = user.GetId();
        var usesKilograms = await UsesKilogramsAsync(db, ownerId, cancellationToken);
        var found = await (
            from logged in db.LoggedMovements.AsNoTracking()
            join workout in db.Workouts on logged.WorkoutId equals workout.Id
            join movement in db.Movements on logged.MovementId equals movement.Id
            where movement.Id == movementId && workout.OwnerId == ownerId && workout.IsFinished
            orderby workout.Date descending, workout.Id descending, logged.Position
            select new { movement.Name, WorkoutId = workout.Id, workout.Date, logged.Sets }).ToListAsync(cancellationToken);
        var done = found.Where(logged => logged.Sets.Count > 0).ToList();
        if (done.Count == 0)
        {
            return TypedResults.NotFound();
        }

        var times = done.GroupBy(logged => (logged.WorkoutId, logged.Date)).Select(time => new TimeDone(
            time.Key.WorkoutId, time.Key.Date, FindBest(time.SelectMany(logged => logged.Sets), usesKilograms))).ToList();
        var best = times.AsEnumerable().Reverse().MaxBy(time => BestSet.RankOf(time.Set, usesKilograms))!; // The first time that it was reached.
        return TypedResults.Ok(new ProgressDetails(movementId, done[0].Name, usesKilograms, best, times));
    }

    private static TargetNumbers FindBest(IEnumerable<SetTarget> sets, bool usesKilograms) =>
        sets.Select(TargetNumbers.From).MaxBy(set => BestSet.RankOf(set, usesKilograms))!;

    private static Task<bool> UsesKilogramsAsync(WorkoutsDbContext db, Guid ownerId, CancellationToken cancellationToken) =>
        db.People.Where(person => person.Id == ownerId).Select(person => person.UsesKilograms).SingleAsync(cancellationToken);
}

/// <summary>The unit to show the weights in, and every movement that was done.</summary>
public sealed record ProgressList(bool UsesKilograms, IReadOnlyList<MovementProgress> Movements);

public sealed record MovementProgress(Guid Id, string Name, TimeDone Last);

/// <summary>One movement: the best set ever, and that of each time. The newest time comes first.</summary>
public sealed record ProgressDetails(Guid Id, string Name, bool UsesKilograms, TimeDone Best, IReadOnlyList<TimeDone> Times);

/// <summary>The best set of a movement in one workout.</summary>
public sealed record TimeDone(Guid WorkoutId, DateOnly Date, TargetNumbers Set);
