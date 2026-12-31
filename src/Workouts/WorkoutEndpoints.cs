using System.Security.Claims;
using System.Text.Json;
using LifeSync;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Workouts.Data;

namespace Workouts;

/// <summary>Adds, reads, changes and deletes the workouts that someone logged. People only ever reach their own.</summary>
public static class WorkoutEndpoints
{
    private const int LargestRequest = 1024 * 1024;

    public static void MapWorkouts(this IEndpointRouteBuilder app)
    {
        var workouts = app.MapGroup("/api/workouts").RequireAuthorization();
        workouts.MapGet("/", ListAsync);
        workouts.MapGet("/last", ListLastAsync);
        workouts.MapGet("/{id:guid}", GetAsync);

        // Other sites can't send any of these with someone's cookie: two only accept JSON, the other is a DELETE.
        workouts.MapPost("/", AddAsync).WithMetadata(new RequestSizeLimitAttribute(LargestRequest));
        workouts.MapPut("/{id:guid}", EditAsync).WithMetadata(new RequestSizeLimitAttribute(LargestRequest));
        workouts.MapDelete("/{id:guid}", DeleteAsync);
    }

    /// <summary>The newest day comes first.</summary>
    private static async Task<Ok<List<WorkoutSummary>>> ListAsync(
        ClaimsPrincipal user, WorkoutsDbContext db, CancellationToken cancellationToken) =>
        TypedResults.Ok(await Own(db, user).OrderByDescending(workout => workout.Date).ThenByDescending(workout => workout.Id)
            .Select(workout => new WorkoutSummary(workout.Id, workout.Date, workout.Title, workout.IsFinished))
            .ToListAsync(cancellationToken));

    /// <summary>What the person did the last time, for each movement that is in a finished workout.</summary>
    private static async Task<Ok<List<LastTime>>> ListLastAsync(
        ClaimsPrincipal user, WorkoutsDbContext db, CancellationToken cancellationToken)
    {
        var found = await (
            from logged in LastOfEach(db, user.GetId())
            join workout in db.Workouts on logged.WorkoutId equals workout.Id
            join movement in db.Movements on logged.MovementId equals movement.Id
            select new { movement.Name, workout.Date, logged.Sets }).ToListAsync(cancellationToken);
        return TypedResults.Ok(found.ConvertAll(time => new LastTime(time.Name, time.Date, [.. time.Sets.Select(TargetNumbers.From)])));
    }

    /// <summary>For each movement, the first place in the newest finished workout where any sets of it were done.</summary>
    internal static IQueryable<LoggedMovement> LastOfEach(WorkoutsDbContext db, Guid ownerId) =>
        db.LoggedMovements.FromSql($"""
            SELECT DISTINCT ON (logged."MovementId") logged.*
            FROM "LoggedMovements" AS logged JOIN "Workouts" AS workout ON workout."Id" = logged."WorkoutId"
            WHERE workout."OwnerId" = {ownerId} AND workout."IsFinished" AND jsonb_array_length(logged."Sets") > 0
            ORDER BY logged."MovementId", workout."Date" DESC, workout."Id" DESC, logged."Position"
            """).AsNoTracking();

    // Someone else's workout looks the same as one that doesn't exist.
    private static async Task<Results<Ok<WorkoutDetails>, NotFound>> GetAsync(
        Guid id, ClaimsPrincipal user, WorkoutsDbContext db, CancellationToken cancellationToken) =>
        await FindAsync(id, user, db, cancellationToken) is { } workout
            ? TypedResults.Ok(new WorkoutDetails(workout.Id, workout.UpdatedAtUtc, await DescribeAsync(workout, db, cancellationToken)))
            : TypedResults.NotFound();

    /// <summary>
    /// Adds a workout. Someone who begins one while another is still open gets the open one. When a finished one is already
    /// there, the answer got lost and they tried again, so it is replaced with what they sent now. That also replaces a change
    /// that they made to it somewhere else in between. A conflict means that it was changed at the same moment, or that the ID
    /// is someone else's.
    /// </summary>
    private static async Task<Results<Ok<SavedWorkout>, Conflict>> AddAsync(
        NewWorkout input, ClaimsPrincipal user, WorkoutsDbContext db, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var person = await db.LockPersonAsync(user.GetId(), cancellationToken); // So that they never get two open ones.
        if (!input.Workout!.IsFinished!.Value
            && await Own(db, user).SingleOrDefaultAsync(open => !open.IsFinished, cancellationToken) is { } begun)
        {
            return TypedResults.Ok(new SavedWorkout(begun.Id, begun.UpdatedAtUtc));
        }

        var workout = await FindAsync(input.Id!.Value, user, db, cancellationToken);
        if (workout is null)
        {
            workout = new() { Id = input.Id.Value, OwnerId = person.Id };
            db.Add(workout);
        }
        else if (!input.Workout.IsFinished.Value)
        {
            return TypedResults.Conflict(); // A finished one can't be opened again.
        }

        try
        {
            var saved = await SaveAsync(workout, input.Workout, db, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return TypedResults.Ok(saved);
        }
        catch (DbUpdateException failure) when (WorkoutsDbContext.IsConflict(failure))
        {
            return TypedResults.Conflict();
        }
    }

    /// <summary>
    /// Replaces a workout. A conflict means that it was changed somewhere else after this person opened it. When the change
    /// is already there, it is their own: the answer got lost, and they tried again.
    /// </summary>
    private static async Task<Results<Ok<SavedWorkout>, NotFound, Conflict>> EditAsync(
        Guid id, WorkoutEdit edit, ClaimsPrincipal user, WorkoutsDbContext db, CancellationToken cancellationToken)
    {
        var workout = await FindAsync(id, user, db, cancellationToken);
        if (workout is null)
        {
            return TypedResults.NotFound();
        }

        if (workout.UpdatedAtUtc != edit.UpdatedAtUtc!.Value.UtcDateTime)
        {
            var saved = await DescribeAsync(workout, db, cancellationToken);
            return JsonSerializer.Serialize(saved) == JsonSerializer.Serialize(edit.Workout)
                ? TypedResults.Ok(new SavedWorkout(workout.Id, workout.UpdatedAtUtc))
                : TypedResults.Conflict();
        }

        if (workout.IsFinished && !edit.Workout!.IsFinished!.Value)
        {
            return TypedResults.Conflict();
        }

        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
            var saved = await SaveAsync(workout, edit.Workout!, db, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return TypedResults.Ok(saved);
        }
        catch (DbUpdateConcurrencyException)
        {
            return TypedResults.Conflict();
        }
    }

    private static async Task<Results<NoContent, NotFound>> DeleteAsync(
        Guid id, ClaimsPrincipal user, WorkoutsDbContext db, CancellationToken cancellationToken)
    {
        var deleted = await Own(db, user).Where(workout => workout.Id == id).ExecuteDeleteAsync(cancellationToken);
        return deleted == 0 ? TypedResults.NotFound() : TypedResults.NoContent();
    }

    /// <summary>Needs a transaction, so that the workout and its movements are saved together, or neither.</summary>
    private static async Task<SavedWorkout> SaveAsync(
        Workout workout, WorkoutInput input, WorkoutsDbContext db, CancellationToken cancellationToken)
    {
        var movementIds = await db.SaveMovementsAsync(
            workout.OwnerId, [.. input.Movements!.Select(movement => movement.Name!)], cancellationToken);
        workout.Date = input.Date!.Value;
        workout.Title = input.Title!.Trim();
        workout.IsFinished = input.IsFinished!.Value;
        workout.Movements.Clear();
        workout.Movements.AddRange(input.Movements!.Select((movement, position) => new LoggedMovement
        {
            Position = position,
            MovementId = movementIds[position],
            PlannedSets = movement.Plan!.Sets,
            Targets = [.. movement.Plan.Targets!.Select(target => target.ToTarget())],
            Sets = [.. movement.Sets!.Select(set => set.ToTarget())],
        }));

        workout.UpdatedAtUtc = Versions.Now();
        await db.SaveChangesAsync(cancellationToken);
        return new SavedWorkout(workout.Id, workout.UpdatedAtUtc);
    }

    private static Task<Workout?> FindAsync(Guid id, ClaimsPrincipal user, WorkoutsDbContext db, CancellationToken cancellationToken) =>
        Own(db, user).Include(workout => workout.Movements.OrderBy(movement => movement.Position))
            .SingleOrDefaultAsync(workout => workout.Id == id, cancellationToken);

    private static async Task<WorkoutInput> DescribeAsync(Workout workout, WorkoutsDbContext db, CancellationToken cancellationToken)
    {
        var ids = workout.Movements.Select(movement => movement.MovementId).ToList();
        var names = await db.Movements.Where(movement => ids.Contains(movement.Id))
            .ToDictionaryAsync(movement => movement.Id, movement => movement.Name, cancellationToken);
        return new WorkoutInput(workout.Date, workout.Title, workout.IsFinished, [.. workout.Movements.Select(movement =>
            new LoggedMovementInput(
                names[movement.MovementId],
                new MovementNumbers(movement.PlannedSets, [.. movement.Targets.Select(TargetNumbers.From)]),
                [.. movement.Sets.Select(TargetNumbers.From)]))]);
    }

    private static IQueryable<Workout> Own(WorkoutsDbContext db, ClaimsPrincipal user)
    {
        var ownerId = user.GetId();
        return db.Workouts.Where(workout => workout.OwnerId == ownerId);
    }
}

public sealed record WorkoutSummary(Guid Id, DateOnly Date, string Title, bool IsFinished);

/// <summary>The sets of a movement in the newest workout that has any.</summary>
public sealed record LastTime(string Name, DateOnly Date, IReadOnlyList<TargetNumbers> Sets);

public sealed record WorkoutDetails(Guid Id, DateTime UpdatedAtUtc, WorkoutInput Workout);

/// <summary>Has the new version, so that someone can go on logging without reading the workout again.</summary>
public sealed record SavedWorkout(Guid Id, DateTime UpdatedAtUtc);
