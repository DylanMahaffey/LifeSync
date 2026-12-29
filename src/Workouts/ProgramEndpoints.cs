using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using LifeSync;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Workouts.Data;

namespace Workouts;

/// <summary>Reads and changes the weeks of someone's program, and their sets, reps and weights. People only ever reach their own.</summary>
public static class ProgramEndpoints
{
    /// <summary>The limit is the same as in web/src/program.ts. Change both together.</summary>
    public const int MostWeeks = 52;

    private const int LargestRequest = 512 * 1024;

    public static void MapProgram(this IEndpointRouteBuilder app)
    {
        var program = app.MapGroup("/api/program").RequireAuthorization();
        program.MapGet("/", GetAsync);

        // Other sites can't send any of these with someone's cookie: they only accept JSON, or are a DELETE.
        program.MapPut("/current", SetCurrentWeekAsync);
        program.MapPost("/weeks", AddWeekAsync);
        var week = program.MapGroup("/weeks/{weekId:guid}");
        week.MapDelete("/", DeleteWeekAsync);
        week.MapPut("/{weekday:int:range(1,7)}", ChooseAsync);
        week.MapDelete("/{weekday:int:range(1,7)}", RestAsync);
        week.MapPut("/{weekday:int:range(1,7)}/numbers", SaveNumbersAsync)
            .WithMetadata(new RequestSizeLimitAttribute(LargestRequest));
    }

    private static async Task<Ok<ProgramDetails>> GetAsync(
        ClaimsPrincipal user, WorkoutsDbContext db, CancellationToken cancellationToken)
    {
        var ownerId = user.GetId();
        var person = await db.People.AsNoTracking().SingleAsync(person => person.Id == ownerId, cancellationToken);
        var weeks = await OwnInOrder(db, ownerId).AsNoTracking().Include(week => week.Days).Include(week => week.Movements)
            .AsSplitQuery().ToListAsync(cancellationToken);
        var templates = await db.Days.Where(template => template.OwnerId == ownerId)
            .ToDictionaryAsync(template => template.Id, template => template.MovementIds, cancellationToken);
        return TypedResults.Ok(new ProgramDetails(person.UsesKilograms, person.ProgramStart,
            [.. weeks.Select(week => Describe(week, templates))]));
    }

    /// <summary>Adds a copy of the last week, with its numbers.</summary>
    private static async Task<Results<Ok<SavedWeek>, ValidationProblem>> AddWeekAsync(
        TodayInput input, ClaimsPrincipal user, WorkoutsDbContext db, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var (person, weekIds) = await LockWeeksAsync(db, user.GetId(), cancellationToken);
        if (weekIds.Count >= MostWeeks)
        {
            return Refuse($"A program can have up to {MostWeeks} weeks.");
        }

        await KeepTemplatesAsync(db, person, cancellationToken);
        var lastId = weekIds[^1];
        var last = await db.ProgramWeeks.AsNoTracking().Include(week => week.Days).Include(week => week.Movements)
            .AsSplitQuery().SingleAsync(week => week.Id == lastId, cancellationToken);
        var added = new ProgramWeek
        {
            OwnerId = person.Id,
            Days = [.. last.Days.Select(day => new ProgramDay { Weekday = day.Weekday, DayTemplateId = day.DayTemplateId })],
            Movements = [.. last.Movements.Select(movement => new PlannedMovement
            {
                Weekday = movement.Weekday,
                DayTemplateId = movement.DayTemplateId,
                MovementId = movement.MovementId,
                Repeat = movement.Repeat,
                Sets = movement.Sets,
                Targets = movement.Targets,
            })],
        };
        db.Add(added);
        StartSoThat(person, FindCurrent(person, weekIds.Count, input.Today!.Value), input.Today.Value);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return TypedResults.Ok(new SavedWeek(added.Id));
    }

    /// <summary>The current week stays the same. When it is the one that goes, the one after it takes its place.</summary>
    private static async Task<Results<NoContent, NotFound, ValidationProblem>> DeleteWeekAsync(
        Guid weekId, [CloseToNow] DateOnly today, ClaimsPrincipal user, WorkoutsDbContext db, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var (person, weekIds) = await LockWeeksAsync(db, user.GetId(), cancellationToken);
        var index = weekIds.IndexOf(weekId);
        if (index < 0)
        {
            return TypedResults.NotFound();
        }

        if (weekIds.Count == 1)
        {
            return Refuse("A program needs at least one week.");
        }

        await KeepTemplatesAsync(db, person, cancellationToken);

        var current = FindCurrent(person, weekIds.Count, today);
        StartSoThat(person, index < current ? current - 1 : current, today);
        await db.SaveChangesAsync(cancellationToken);
        await db.ProgramWeeks.Where(week => week.Id == weekId).ExecuteDeleteAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return TypedResults.NoContent();
    }

    private static async Task<Results<Ok<SavedWeek>, NotFound>> SetCurrentWeekAsync(
        CurrentWeekInput input, ClaimsPrincipal user, WorkoutsDbContext db, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var (person, weekIds) = await LockWeeksAsync(db, user.GetId(), cancellationToken);
        var index = weekIds.IndexOf(input.WeekId!.Value);
        if (index < 0)
        {
            return TypedResults.NotFound();
        }

        StartSoThat(person, index, input.Today!.Value);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return TypedResults.Ok(new SavedWeek(weekIds[index]));
    }

    // Someone else's week or day template looks the same as one that doesn't exist.
    private static async Task<Results<NoContent, NotFound>> ChooseAsync(
        Guid weekId, int weekday, ProgramDayInput input, ClaimsPrincipal user, WorkoutsDbContext db, CancellationToken cancellationToken) =>
        await db.SaveProgramDayAsync(user.GetId(), weekId, weekday, input.DayId!.Value, cancellationToken)
            ? TypedResults.NoContent()
            : TypedResults.NotFound();

    private static async Task<Results<NoContent, NotFound>> RestAsync(
        Guid weekId, int weekday, ClaimsPrincipal user, WorkoutsDbContext db, CancellationToken cancellationToken)
    {
        if (!await OwnInOrder(db, user.GetId()).AnyAsync(week => week.Id == weekId, cancellationToken))
        {
            return TypedResults.NotFound();
        }

        await db.ProgramDays.Where(day => day.WeekId == weekId && day.Weekday == weekday).ExecuteDeleteAsync(cancellationToken);
        return TypedResults.NoContent();
    }

    /// <summary>
    /// Replaces the numbers of one day. A conflict means that the week is gone, that the day got another template, or that
    /// its template was changed, after this person opened it. The numbers could then end up at the wrong movement.
    /// </summary>
    private static async Task<Results<Ok<SavedDay>, Conflict>> SaveNumbersAsync(
        Guid weekId, int weekday, NumbersInput input, ClaimsPrincipal user, WorkoutsDbContext db, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var (person, weekIds) = await LockWeeksAsync(db, user.GetId(), cancellationToken);
        if (!weekIds.Contains(weekId))
        {
            return TypedResults.Conflict();
        }

        var templateId = await db.ProgramDays.Where(day => day.WeekId == weekId && day.Weekday == weekday)
            .Select(day => (Guid?)day.DayTemplateId).SingleOrDefaultAsync(cancellationToken);

        // Locked, so that the template stays as it is.
        var templates = await db.Days.FromSql($"""SELECT * FROM "Days" WHERE "Id" = {templateId} FOR UPDATE""")
            .AsNoTracking().ToListAsync(cancellationToken);
        if (templates is not [var template] || template.UpdatedAtUtc != input.DayUpdatedAtUtc!.Value.UtcDateTime
            || template.MovementIds.Count != input.Movements!.Count)
        {
            return TypedResults.Conflict();
        }

        await db.PlannedMovements
            .Where(movement => movement.WeekId == weekId && movement.Weekday == weekday && movement.DayTemplateId == template.Id)
            .ExecuteDeleteAsync(cancellationToken);
        db.AddRange(CountRepeats(template.MovementIds).Zip(input.Movements, (movement, numbers) => new PlannedMovement
        {
            WeekId = weekId,
            Weekday = weekday,
            DayTemplateId = template.Id,
            MovementId = movement.Id,
            Repeat = movement.Repeat,
            Sets = numbers.Sets,
            Targets = [.. numbers.Targets!.Select(target => target.ToTarget())],
        }).Where(movement => movement.Sets is not null || movement.Targets.Count > 0));
        person.UsesKilograms = input.UsesKilograms!.Value;
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return TypedResults.Ok(new SavedDay(template.Id));
    }

    /// <summary>Tells the same movement in one day apart, by how often it came before.</summary>
    private static IEnumerable<(Guid Id, int Repeat)> CountRepeats(List<Guid> movementIds) =>
        movementIds.Select((id, index) => (id, movementIds.Take(index).Count(earlier => earlier == id)));

    private static WeekDetails Describe(ProgramWeek week, Dictionary<Guid, List<Guid>> templates)
    {
        var planned = week.Movements.ToDictionary(movement => (movement.Weekday, movement.DayTemplateId, movement.MovementId, movement.Repeat));
        return new(week.Id, [.. week.Days.Where(day => templates.ContainsKey(day.DayTemplateId)).OrderBy(day => day.Weekday)
            .Select(day => new ProgramDayDetails(day.Weekday, day.DayTemplateId, [.. CountRepeats(templates[day.DayTemplateId])
                .Select(movement => Describe(planned.GetValueOrDefault((day.Weekday, day.DayTemplateId, movement.Id, movement.Repeat))))]))]);
    }

    private static MovementNumbers Describe(PlannedMovement? planned) => new(planned?.Sets,
        [.. (planned?.Targets ?? []).Select(TargetNumbers.From)]);

    private static IQueryable<ProgramWeek> OwnInOrder(WorkoutsDbContext db, Guid ownerId) =>
        db.ProgramWeeks.Where(week => week.OwnerId == ownerId).OrderBy(week => week.Id);

    /// <summary>
    /// Locks the person, so that two changes to their weeks at the same time wait for each other. Always do this before
    /// locking anything else, or two changes could each wait for what the other has locked.
    /// </summary>
    private static async Task<(Person Person, List<Guid> WeekIds)> LockWeeksAsync(
        WorkoutsDbContext db, Guid ownerId, CancellationToken cancellationToken)
    {
        var person = await db.People.FromSql($"""SELECT * FROM "People" WHERE "Id" = {ownerId} FOR UPDATE""")
            .SingleAsync(cancellationToken);
        return (person, await OwnInOrder(db, ownerId).Select(week => week.Id).ToListAsync(cancellationToken));
    }

    /// <summary>
    /// Locks the person's day templates, so that none can be deleted until this is done. Deleting one also deletes days and
    /// numbers, which would get in the way of copying or deleting those of a week.
    /// </summary>
    private static Task<int> KeepTemplatesAsync(WorkoutsDbContext db, Person person, CancellationToken cancellationToken) =>
        db.Database.ExecuteSqlAsync($"""SELECT 1 FROM "Days" WHERE "OwnerId" = {person.Id} FOR KEY SHARE""", cancellationToken);

    private static ValidationProblem Refuse(string reason) =>
        TypedResults.ValidationProblem(new Dictionary<string, string[]> { [nameof(ProgramDetails.Weeks)] = [reason] });

    /// <summary>The place of the week that this date is in, from 0. findPlace in web/src/program.ts counts the same way.</summary>
    private static int FindCurrent(Person person, int weeks, DateOnly today)
    {
        var passed = (MondayOf(today).DayNumber - person.ProgramStart.DayNumber) / 7;
        return ((passed % weeks) + weeks) % weeks; // Also right for a start that is still to come.
    }

    /// <summary>Changes when the program started, so that the week at this place is the current one.</summary>
    private static void StartSoThat(Person person, int current, DateOnly today) =>
        person.ProgramStart = MondayOf(today).AddDays(-7 * current);

    private static DateOnly MondayOf(DateOnly date) => date.AddDays(-(((int)date.DayOfWeek + 6) % 7));
}

public sealed record ProgramDayInput([Required] Guid? DayId);

/// <summary>The start is a Monday on which the first week started.</summary>
public sealed record ProgramDetails(bool UsesKilograms, DateOnly Start, IReadOnlyList<WeekDetails> Weeks);

/// <summary>Only has the workout days. The others are rest days.</summary>
public sealed record WeekDetails(Guid Id, IReadOnlyList<ProgramDayDetails> Days);

/// <summary>The numbers are in the order of the movements in the day template.</summary>
public sealed record ProgramDayDetails(int Weekday, Guid DayId, IReadOnlyList<MovementNumbers> Numbers);

public sealed record SavedWeek(Guid Id);
