using System.Security.Claims;
using LifeSync;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Workouts.Data;

namespace Workouts;

/// <summary>Adds, reads, edits and deletes day templates. People only ever reach their own.</summary>
public static class DayEndpoints
{
    private const int LargestRequest = 128 * 1024;

    public static void MapDays(this IEndpointRouteBuilder app)
    {
        var days = app.MapGroup("/api/days").RequireAuthorization();
        days.MapGet("/", ListAsync);
        days.MapGet("/{id:guid}", GetAsync);

        // These only accept JSON, which other sites can't send with someone's cookie.
        days.MapPost("/", AddAsync).WithMetadata(new RequestSizeLimitAttribute(LargestRequest));
        days.MapPut("/{id:guid}", EditAsync).WithMetadata(new RequestSizeLimitAttribute(LargestRequest));

        // Browsers don't let other sites send a DELETE.
        days.MapDelete("/{id:guid}", DeleteAsync);

        app.MapGet("/api/movements", ListMovementsAsync).RequireAuthorization();
    }

    // Version 7 IDs start with the time, so this is the order in which the days were added.
    private static async Task<Ok<List<DayDetails>>> ListAsync(
        ClaimsPrincipal user, WorkoutsDbContext db, CancellationToken cancellationToken)
    {
        var days = await Own(db.Days, user).AsNoTracking().OrderBy(day => day.Id).ToListAsync(cancellationToken);
        return TypedResults.Ok(await DescribeAsync(days, db, cancellationToken));
    }

    // Someone else's day looks the same as one that doesn't exist.
    private static async Task<Results<Ok<DayDetails>, NotFound>> GetAsync(
        Guid id, ClaimsPrincipal user, WorkoutsDbContext db, CancellationToken cancellationToken)
    {
        var days = await Own(db.Days, user).AsNoTracking().Where(day => day.Id == id).ToListAsync(cancellationToken);
        var described = await DescribeAsync(days, db, cancellationToken);
        return described is [var day] ? TypedResults.Ok(day) : TypedResults.NotFound();
    }

    /// <summary>
    /// Adds a day. When it is already there, the answer got lost and they tried again, so it is replaced with what they sent
    /// now. A conflict means that it was changed at the same moment, or that the ID is someone else's.
    /// </summary>
    private static async Task<Results<Created<SavedDay>, Conflict>> AddAsync(
        NewDay input, ClaimsPrincipal user, WorkoutsDbContext db, CancellationToken cancellationToken)
    {
        var id = input.Id!.Value;
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var person = await db.LockPersonAsync(user.GetId(), cancellationToken); // So that it isn't added twice at once.
        var day = await Own(db.Days, user).SingleOrDefaultAsync(day => day.Id == id, cancellationToken);
        if (day is null)
        {
            day = new() { Id = id, OwnerId = person.Id, Title = input.Day!.Title! };
            db.Add(day);
        }

        try
        {
            await SaveAsync(day, input.Day!, db, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return TypedResults.Created($"/api/days/{id}", new SavedDay(id));
        }
        catch (DbUpdateException failure) when (WorkoutsDbContext.IsConflict(failure))
        {
            return TypedResults.Conflict();
        }
    }

    // A conflict means that the day was changed or deleted somewhere else after this person opened it.
    private static async Task<Results<Ok<SavedDay>, NotFound, Conflict>> EditAsync(
        Guid id, DayEdit edit, ClaimsPrincipal user, WorkoutsDbContext db, CancellationToken cancellationToken)
    {
        var day = await Own(db.Days, user).SingleOrDefaultAsync(day => day.Id == id, cancellationToken);
        if (day is null)
        {
            return TypedResults.NotFound();
        }

        db.Entry(day).Property(d => d.UpdatedAtUtc).OriginalValue = edit.UpdatedAtUtc!.Value.UtcDateTime;
        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
            await SaveAsync(day, edit.Day!, db, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return TypedResults.Ok(new SavedDay(day.Id));
        }
        catch (DbUpdateConcurrencyException)
        {
            return TypedResults.Conflict();
        }
    }

    private static async Task<Results<NoContent, NotFound>> DeleteAsync(
        Guid id, ClaimsPrincipal user, WorkoutsDbContext db, CancellationToken cancellationToken)
    {
        var deleted = await Own(db.Days, user).Where(day => day.Id == id).ExecuteDeleteAsync(cancellationToken);
        return deleted == 0 ? TypedResults.NotFound() : TypedResults.NoContent();
    }

    /// <summary>The names of the movements that the person has used, to suggest them again.</summary>
    private static async Task<Ok<List<string>>> ListMovementsAsync(
        ClaimsPrincipal user, WorkoutsDbContext db, CancellationToken cancellationToken)
    {
        var ownerId = user.GetId();
        return TypedResults.Ok(await db.Movements.Where(movement => movement.OwnerId == ownerId)
            .Select(movement => movement.Name).ToListAsync(cancellationToken));
    }

    /// <summary>Needs a transaction, so that the day and its movements are saved together, or neither.</summary>
    private static async Task SaveAsync(
        DayTemplate day, DayInput input, WorkoutsDbContext db, CancellationToken cancellationToken)
    {
        day.Title = input.Title!.Trim();
        day.MovementIds = await db.SaveMovementsAsync(day.OwnerId, input.Movements!, cancellationToken);
        day.UpdatedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Adds the names of their movements to days of one person.</summary>
    private static async Task<List<DayDetails>> DescribeAsync(
        List<DayTemplate> days, WorkoutsDbContext db, CancellationToken cancellationToken)
    {
        var ids = days.SelectMany(day => day.MovementIds).Distinct().ToList();
        var names = await db.Movements.Where(movement => ids.Contains(movement.Id))
            .ToDictionaryAsync(movement => movement.Id, movement => movement.Name, cancellationToken);
        return [.. days.Select(day => new DayDetails(
            day.Id, day.Title, [.. day.MovementIds.Select(id => names[id])], day.UpdatedAtUtc))];
    }

    private static IQueryable<DayTemplate> Own(IQueryable<DayTemplate> days, ClaimsPrincipal user)
    {
        var ownerId = user.GetId();
        return days.Where(day => day.OwnerId == ownerId);
    }
}

public sealed record DayDetails(Guid Id, string Title, IReadOnlyList<string> Movements, DateTime UpdatedAtUtc);

public sealed record SavedDay(Guid Id);
