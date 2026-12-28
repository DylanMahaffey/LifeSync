using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using LifeSync;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Workouts.Data;

namespace Workouts;

/// <summary>Reads and changes the week that someone repeats, and its sets, reps and weights. People only ever reach their own.</summary>
public static class ProgramEndpoints
{
    private const int LargestRequest = 512 * 1024;

    public static void MapProgram(this IEndpointRouteBuilder app)
    {
        var program = app.MapGroup("/api/program").RequireAuthorization();
        program.MapGet("/", GetAsync);

        // Other sites can't send any of these with someone's cookie: two only accept JSON, the other is a DELETE.
        program.MapPut("/{weekday:int:range(1,7)}", ChooseAsync);
        program.MapDelete("/{weekday:int:range(1,7)}", RestAsync);
        program.MapPut("/{weekday:int:range(1,7)}/numbers", SaveNumbersAsync)
            .WithMetadata(new RequestSizeLimitAttribute(LargestRequest));
    }

    private static async Task<Ok<ProgramDetails>> GetAsync(
        ClaimsPrincipal user, WorkoutsDbContext db, CancellationToken cancellationToken)
    {
        var ownerId = user.GetId();
        var usesKilograms = await db.People.Where(person => person.Id == ownerId)
            .Select(person => person.UsesKilograms).SingleOrDefaultAsync(cancellationToken);
        var days = await Own(db, user).OrderBy(day => day.Weekday)
            .Join(db.Days, day => day.DayTemplateId, template => template.Id, (day, template) => new { day.Weekday, template.Id, template.MovementIds })
            .ToListAsync(cancellationToken);
        var planned = await db.PlannedMovements.AsNoTracking().Where(movement => movement.OwnerId == ownerId)
            .ToDictionaryAsync(movement => (movement.Weekday, movement.DayTemplateId, movement.MovementId, movement.Repeat), cancellationToken);
        return TypedResults.Ok(new ProgramDetails(usesKilograms, [.. days.Select(day => new ProgramDayDetails(
            day.Weekday, day.Id, [.. CountRepeats(day.MovementIds).Select(movement =>
                Describe(planned.GetValueOrDefault((day.Weekday, day.Id, movement.Id, movement.Repeat))))]))]));
    }

    // Someone else's day template looks the same as one that doesn't exist.
    private static async Task<Results<NoContent, NotFound>> ChooseAsync(
        int weekday, ProgramDayInput input, ClaimsPrincipal user, WorkoutsDbContext db, CancellationToken cancellationToken) =>
        await db.SaveProgramDayAsync(user.GetId(), weekday, input.DayId!.Value, cancellationToken)
            ? TypedResults.NoContent()
            : TypedResults.NotFound();

    private static async Task<NoContent> RestAsync(
        int weekday, ClaimsPrincipal user, WorkoutsDbContext db, CancellationToken cancellationToken)
    {
        await Own(db, user).Where(day => day.Weekday == weekday).ExecuteDeleteAsync(cancellationToken);
        return TypedResults.NoContent();
    }

    /// <summary>
    /// Replaces the numbers of one day. A conflict means that the day got another template, or that its template was
    /// changed, after this person opened it. The numbers could then end up at the wrong movement.
    /// </summary>
    private static async Task<Results<Ok<SavedDay>, Conflict>> SaveNumbersAsync(
        int weekday, NumbersInput input, ClaimsPrincipal user, WorkoutsDbContext db, CancellationToken cancellationToken)
    {
        var ownerId = user.GetId();
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var templateId = await Own(db, user).Where(day => day.Weekday == weekday)
            .Select(day => (Guid?)day.DayTemplateId).SingleOrDefaultAsync(cancellationToken);

        // Locked, so that two saves at the same time wait for each other, and the template stays as it is.
        var templates = await db.Days.FromSql($"""SELECT * FROM "Days" WHERE "Id" = {templateId} FOR UPDATE""")
            .AsNoTracking().ToListAsync(cancellationToken);
        if (templates is not [var template] || template.UpdatedAtUtc != input.DayUpdatedAtUtc!.Value.UtcDateTime
            || template.MovementIds.Count != input.Movements!.Count)
        {
            return TypedResults.Conflict();
        }

        await db.PlannedMovements
            .Where(movement => movement.OwnerId == ownerId && movement.Weekday == weekday && movement.DayTemplateId == template.Id)
            .ExecuteDeleteAsync(cancellationToken);
        db.AddRange(CountRepeats(template.MovementIds).Zip(input.Movements, (movement, numbers) => new PlannedMovement
        {
            OwnerId = ownerId,
            Weekday = weekday,
            DayTemplateId = template.Id,
            MovementId = movement.Id,
            Repeat = movement.Repeat,
            Sets = numbers.Sets,
            Targets = [.. numbers.Targets!.Select(target => new SetTarget
            {
                Reps = target.Reps,
                RepsTo = target.RepsTo,
                Seconds = target.Seconds,
                Weight = target.Weight,
                InKilograms = target.InKilograms,
            })],
        }).Where(movement => movement.Sets is not null || movement.Targets.Count > 0));
        await db.SaveChangesAsync(cancellationToken);
        await db.People.Where(person => person.Id == ownerId).ExecuteUpdateAsync(
            person => person.SetProperty(p => p.UsesKilograms, input.UsesKilograms!.Value), cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return TypedResults.Ok(new SavedDay(template.Id));
    }

    /// <summary>Tells the same movement in one day apart, by how often it came before.</summary>
    private static IEnumerable<(Guid Id, int Repeat)> CountRepeats(List<Guid> movementIds) =>
        movementIds.Select((id, index) => (id, movementIds.Take(index).Count(earlier => earlier == id)));

    private static MovementNumbers Describe(PlannedMovement? planned) => new(planned?.Sets,
        [.. (planned?.Targets ?? []).Select(target => new TargetNumbers(target.Reps, target.RepsTo, target.Seconds, target.Weight, target.InKilograms))]);

    private static IQueryable<ProgramDay> Own(WorkoutsDbContext db, ClaimsPrincipal user)
    {
        var ownerId = user.GetId();
        return db.ProgramDays.Where(day => day.OwnerId == ownerId);
    }
}

public sealed record ProgramDayInput([Required] Guid? DayId);

/// <summary>Only has the workout days. The others are rest days.</summary>
public sealed record ProgramDetails(bool UsesKilograms, IReadOnlyList<ProgramDayDetails> Days);

/// <summary>The numbers are in the order of the movements in the day template.</summary>
public sealed record ProgramDayDetails(int Weekday, Guid DayId, IReadOnlyList<MovementNumbers> Numbers);
