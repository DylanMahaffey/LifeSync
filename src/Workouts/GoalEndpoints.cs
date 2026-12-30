using System.Data;
using System.Security.Claims;
using LifeSync;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Workouts.Data;

namespace Workouts;

/// <summary>
/// Reads, saves and deletes someone's goal. Nothing about their body is stored before they agreed to it, and deleting the
/// goal deletes all of it, also the weights that they logged. People only ever reach their own.
/// </summary>
public static class GoalEndpoints
{
    public static void MapGoal(this IEndpointRouteBuilder app)
    {
        var goal = app.MapGroup("/api/goal").RequireAuthorization();
        goal.MapGet("/", GetAsync);

        // Other sites can't send any of these with someone's cookie: they only accept JSON, or are a DELETE.
        goal.MapPut("/", SaveAsync);
        goal.MapPut("/numbers", SaveNumbersAsync);
        goal.MapPut("/hidden", HideAsync);
        goal.MapDelete("/", DeleteAsync);
    }

    private static async Task<Ok<GoalState>> GetAsync(ClaimsPrincipal user, WorkoutsDbContext db, CancellationToken cancellationToken)
    {
        // Both queries see the same moment, also when the goal is deleted in between.
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken);
        var ownerId = user.GetId();
        var person = await db.People.AsNoTracking().SingleAsync(person => person.Id == ownerId, cancellationToken);
        var goal = await db.Goals.AsNoTracking().SingleOrDefaultAsync(goal => goal.OwnerId == ownerId, cancellationToken);
        return TypedResults.Ok(new GoalState(person.HidesGoal, person.UsesKilograms, goal is null ? null : Describe(goal)));
    }

    /// <summary>
    /// Saves the answers, and goes back to the calculated numbers. A page that was opened before the last change can't undo
    /// it, and can't bring back a deleted goal, because that needs a new agreement.
    /// </summary>
    private static async Task<Results<Ok<GoalDetails>, NotFound, Conflict, ValidationProblem>> SaveAsync(
        GoalInput input, ClaimsPrincipal user, WorkoutsDbContext db, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var person = await db.LockPersonAsync(user.GetId(), cancellationToken); // So that they never get two.
        var goal = await db.Goals.SingleOrDefaultAsync(goal => goal.OwnerId == person.Id, cancellationToken);
        var now = Versions.Now();
        if (goal is not null)
        {
            if (goal.UpdatedAtUtc != input.UpdatedAtUtc?.UtcDateTime)
            {
                return TypedResults.Conflict();
            }
        }
        else if (input.AgreedTo is { } agreement)
        {
            goal = new() { Id = Guid.CreateVersion7(), OwnerId = person.Id, AgreedTo = agreement, AgreedAtUtc = now };
            db.Add(goal);
            person.AgreeToWeights(agreement, now); // The same text also says that their weights are stored.
        }
        else
        {
            return TypedResults.NotFound();
        }

        (goal.Kind, goal.Pace, goal.Activity, goal.Formula) = (input.Kind!.Value, input.Pace, input.Activity!.Value, input.Formula!.Value);
        (goal.BirthYear, goal.Height, goal.Weight, goal.InKilograms) =
            (input.BirthYear!.Value, input.Height!.Value, input.Weight!.Value, input.InKilograms!.Value);
        (goal.OwnCalories, goal.OwnProteinFrom, goal.OwnProteinTo) = (null, null, null);
        goal.UpdatedAtUtc = now;
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return TypedResults.Ok(Describe(goal));
    }

    private static async Task<Results<Ok<GoalDetails>, NotFound, Conflict, ValidationProblem>> SaveNumbersAsync(
        OwnNumbersEdit edit, ClaimsPrincipal user, WorkoutsDbContext db, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var person = await db.LockPersonAsync(user.GetId(), cancellationToken); // So that the goal stays the same meanwhile.
        if (await db.Goals.SingleOrDefaultAsync(goal => goal.OwnerId == person.Id, cancellationToken) is not { } goal)
        {
            return TypedResults.NotFound();
        }

        if (goal.UpdatedAtUtc != edit.UpdatedAtUtc!.Value.UtcDateTime)
        {
            return TypedResults.Conflict();
        }

        var numbers = edit.Numbers!;
        var lowest = Nutrition.LowestCalories(goal.Formula);
        if (numbers.Calories < lowest)
        {
            return Refusals.Because($"Fewer than {lowest} calories a day need a doctor's advice.");
        }

        (goal.OwnCalories, goal.OwnProteinFrom, goal.OwnProteinTo) = (numbers.Calories, numbers.ProteinFrom, numbers.ProteinTo);
        goal.UpdatedAtUtc = Versions.Now();
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return TypedResults.Ok(Describe(goal));
    }

    private static async Task<Ok<HiddenInput>> HideAsync(
        HiddenInput input, ClaimsPrincipal user, WorkoutsDbContext db, CancellationToken cancellationToken)
    {
        await SetHiddenAsync(db, user.GetId(), input.IsHidden!.Value, cancellationToken);
        return TypedResults.Ok(input);
    }

    /// <summary>Someone who deletes their goal isn't asked for a new one either.</summary>
    private static async Task<NoContent> DeleteAsync(ClaimsPrincipal user, WorkoutsDbContext db, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var ownerId = user.GetId();
        await SetHiddenAsync(db, ownerId, true, cancellationToken); // Also locks the person, like every change to the goal.
        await db.Goals.Where(goal => goal.OwnerId == ownerId).ExecuteDeleteAsync(cancellationToken);
        await WeightEndpoints.DeleteAllAsync(db, ownerId, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return TypedResults.NoContent();
    }

    private static Task<int> SetHiddenAsync(WorkoutsDbContext db, Guid ownerId, bool isHidden, CancellationToken cancellationToken) =>
        db.People.Where(person => person.Id == ownerId)
            .ExecuteUpdateAsync(person => person.SetProperty(p => p.HidesGoal, isHidden), cancellationToken);

    private static GoalDetails Describe(Goal goal) => new(
        goal.UpdatedAtUtc, goal.Kind, goal.Pace, goal.BirthYear, goal.Height, goal.Weight, goal.InKilograms, goal.Activity, goal.Formula,
        Nutrition.Calculate(goal, DateTime.UtcNow.Year), Nutrition.LowestCalories(goal.Formula),
        new(goal.OwnCalories, goal.OwnProteinFrom, goal.OwnProteinTo));
}

/// <summary>
/// What the pages need to know about someone's goal. It is null when they have none. A new one starts with the unit that
/// they use for lifting.
/// </summary>
public sealed record GoalState(bool IsHidden, bool UsesKilograms, GoalDetails? Goal);

/// <summary>The answers, what they give, and what the person chose instead of it.</summary>
public sealed record GoalDetails(
    DateTime UpdatedAtUtc, GoalKind Kind, Pace? Pace, int BirthYear, decimal Height, decimal Weight, bool InKilograms, Activity Activity, Formula Formula,
    DailyNumbers Calculated, int LowestCalories, OwnNumbersInput Own);
