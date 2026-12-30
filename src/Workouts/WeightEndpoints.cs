using System.Security.Claims;
using LifeSync;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Workouts.Data;

namespace Workouts;

/// <summary>
/// Reads, saves and deletes what someone weighed. Nothing is stored before they agreed to it, here or with a goal. People
/// only ever reach their own.
/// </summary>
public static class WeightEndpoints
{
    public static void MapWeights(this IEndpointRouteBuilder app)
    {
        var weights = app.MapGroup("/api/weights").RequireAuthorization();
        weights.MapGet("/", ListAsync);

        // Other sites can't send any of these with someone's cookie: one only accepts JSON, the others are a DELETE.
        weights.MapPut("/", SaveAsync);
        weights.MapDelete("/", StopAsync);
        weights.MapDelete("/{date}", DeleteAsync);
    }

    /// <summary>The newest day comes first. The start page only asks for the ones it needs.</summary>
    private static async Task<Ok<WeightState>> ListAsync(
        DateOnly? from, ClaimsPrincipal user, WorkoutsDbContext db, CancellationToken cancellationToken)
    {
        var ownerId = user.GetId();
        var own = db.BodyWeights.Where(weight => weight.OwnerId == ownerId).OrderByDescending(weight => weight.Date);
        return TypedResults.Ok(await db.People.Where(person => person.Id == ownerId).Select(person => new WeightState(
            person.WeightAgreedTo != null,
            own.Select(weight => (bool?)weight.InKilograms).FirstOrDefault()
                ?? db.Goals.Where(goal => goal.OwnerId == ownerId).Select(goal => (bool?)goal.InKilograms).FirstOrDefault()
                ?? person.UsesKilograms,
            own.Where(weight => from == null || weight.Date >= from)
                .Select(weight => new WeightDetails(weight.Date, weight.Weight, weight.InKilograms)).ToList()))
            .SingleAsync(cancellationToken));
    }

    /// <summary>
    /// Saves the weight of a day, in place of the one that was there. A page that was left open can't start again after
    /// everything was deleted, because that needs a new agreement.
    /// </summary>
    private static async Task<Results<Ok<WeightDetails>, ValidationProblem>> SaveAsync(
        WeightInput input, ClaimsPrincipal user, WorkoutsDbContext db, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var person = await db.LockPersonAsync(user.GetId(), cancellationToken); // So that a day never gets two.
        if (person.WeightAgreedTo is null && input.AgreedTo is null)
        {
            return Refusals.Because("Your weight isn't tracked anymore. Reload the page to start again.");
        }

        person.AgreeToWeights(input.AgreedTo, DateTime.UtcNow);
        var date = input.Date!.Value;
        var weight = await db.BodyWeights.SingleOrDefaultAsync(weight => weight.OwnerId == person.Id && weight.Date == date, cancellationToken);
        if (weight is null)
        {
            weight = new() { Id = Guid.CreateVersion7(), OwnerId = person.Id, Date = date };
            db.Add(weight);
        }

        (weight.Weight, weight.InKilograms) = (input.Weight!.Value, input.InKilograms!.Value);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return TypedResults.Ok(new WeightDetails(weight.Date, weight.Weight, weight.InKilograms));
    }

    private static async Task<Results<NoContent, NotFound>> DeleteAsync(
        DateOnly date, ClaimsPrincipal user, WorkoutsDbContext db, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var person = await db.LockPersonAsync(user.GetId(), cancellationToken); // So that it isn't being saved meanwhile.
        var deleted = await db.BodyWeights.Where(weight => weight.OwnerId == person.Id && weight.Date == date).ExecuteDeleteAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return deleted == 0 ? TypedResults.NotFound() : TypedResults.NoContent();
    }

    private static async Task<NoContent> StopAsync(ClaimsPrincipal user, WorkoutsDbContext db, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await DeleteAllAsync(db, user.GetId(), cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return TypedResults.NoContent();
    }

    /// <summary>Deletes every weight and the agreement to store them. Needs a transaction, and locks the person first.</summary>
    internal static async Task DeleteAllAsync(WorkoutsDbContext db, Guid ownerId, CancellationToken cancellationToken)
    {
        await db.People.Where(person => person.Id == ownerId).ExecuteUpdateAsync(
            person => person.SetProperty(p => p.WeightAgreedTo, (int?)null).SetProperty(p => p.WeightAgreedAtUtc, (DateTime?)null),
            cancellationToken);
        await db.BodyWeights.Where(weight => weight.OwnerId == ownerId).ExecuteDeleteAsync(cancellationToken);
    }
}

/// <summary>
/// Whether someone agreed to store their weight, and the unit to ask for it in: that of their newest weight, or else of
/// their goal, or else the one that they use for lifting.
/// </summary>
public sealed record WeightState(bool IsTracked, bool InKilograms, IReadOnlyList<WeightDetails> Weights);

public sealed record WeightDetails(DateOnly Date, decimal Weight, bool InKilograms);
