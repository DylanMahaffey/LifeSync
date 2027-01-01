using System.ComponentModel.DataAnnotations;
using System.Data;
using System.Security.Claims;
using LifeSync;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Workouts.Data;

namespace Workouts;

/// <summary>Reads and changes the weeks of someone's programs, and their sets, reps and weights. People only ever reach their own.</summary>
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
        week.MapGet("/", GetByWeekAsync);
        week.MapDelete("/", DeleteWeekAsync);
        week.MapPut("/{weekday:int:range(1,7)}", ChooseAsync);
        week.MapDelete("/{weekday:int:range(1,7)}", RestAsync);
        week.MapPut("/{weekday:int:range(1,7)}/numbers", SaveNumbersAsync)
            .WithMetadata(new RequestSizeLimitAttribute(LargestRequest));
    }

    /// <summary>The current program.</summary>
    private static async Task<Ok<ProgramDetails>> GetAsync(
        ClaimsPrincipal user, WorkoutsDbContext db, CancellationToken cancellationToken) =>
        TypedResults.Ok((await DescribeAsync(Own(db, user).Where(program => program.IsCurrent), user, db, cancellationToken))!);

    /// <summary>The program that has this week, with all of its weeks.</summary>
    private static async Task<Results<Ok<ProgramDetails>, NotFound>> GetByWeekAsync(
        Guid weekId, ClaimsPrincipal user, WorkoutsDbContext db, CancellationToken cancellationToken) =>
        await DescribeAsync(WithWeek(db, user, weekId), user, db, cancellationToken) is { } program
            ? TypedResults.Ok(program)
            : TypedResults.NotFound();

    private static async Task<ProgramDetails?> DescribeAsync(
        IQueryable<SavedProgram> programs, ClaimsPrincipal user, WorkoutsDbContext db, CancellationToken cancellationToken)
    {
        // Every query sees the same moment, also when the person switches to another program in between.
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken);
        var ownerId = user.GetId();
        var person = await db.People.AsNoTracking().SingleAsync(person => person.Id == ownerId, cancellationToken);
        var program = await WithContents(programs).SingleOrDefaultAsync(cancellationToken);
        var templates = await LoadTemplatesAsync(db, ownerId, cancellationToken);
        if (program is null)
        {
            return null;
        }

        var changes = await db.ChangedDates.AsNoTracking().Where(changed => changed.ProgramId == program.Id).OrderBy(changed => changed.Date)
            .Select(changed => new ChangedDateDetails(changed.Date, changed.DayTemplateId)).ToListAsync(cancellationToken);
        return new(program.Id, program.Name, program.IsCurrent, person.UsesKilograms, person.ProgramStart, person.LogsCountFrom, person.SkippedUntil,
            changes, [.. program.Weeks.Select(week => new WeekDetails(week.Id, [.. DaysOf(week, templates)
                .Select(day => new ProgramDayDetails(day.Weekday, day.DayId, [.. day.Movements.Select(Describe)]))]))]);
    }

    /// <summary>
    /// Adds a copy of the last week, with its numbers. The current week stays the same. When there is already a week after the
    /// last one that the page shows, it returns that one: the answer got lost, or the week was added in another tab.
    /// </summary>
    private static async Task<Results<Ok<SavedWeek>, NotFound, ValidationProblem>> AddWeekAsync(
        NewWeekInput input, ClaimsPrincipal user, WorkoutsDbContext db, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var person = await db.LockPersonAsync(user.GetId(), cancellationToken);
        var program = await LoadAsync(Own(db, user).Where(program => program.Id == input.ProgramId), cancellationToken);
        if (program is null)
        {
            return TypedResults.NotFound();
        }

        var place = program.Weeks.FindIndex(week => week.Id == input.LastWeekId);
        if (place < 0)
        {
            return Refusals.Because("The last week on this page has been deleted. Reload the page, and add a week then.");
        }

        if (place < program.Weeks.Count - 1)
        {
            return TypedResults.Ok(new SavedWeek(program.Weeks[place + 1].Id));
        }

        if (program.Weeks.Count >= MostWeeks)
        {
            return Refusals.Because($"A program can have up to {MostWeeks} weeks.");
        }

        await db.KeepTemplatesAsync(person.Id, cancellationToken);
        var lastId = program.Weeks[^1].Id;
        var last = await db.ProgramWeeks.AsNoTracking().Include(week => week.Days).Include(week => week.Movements)
            .AsSplitQuery().SingleAsync(week => week.Id == lastId, cancellationToken);
        var added = last.Copy(Guid.CreateVersion7());
        added.ProgramId = program.Id;
        db.Add(added);
        if (program.IsCurrent)
        {
            var current = FindCurrent(person, program.Weeks.Count, input.Today!.Value);
            await Rounds.MoveSoThatAsync(db, person, program.Weeks.Count, current, input.Today.Value, cancellationToken);
        }

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return TypedResults.Ok(new SavedWeek(added.Id));
    }

    /// <summary>The current week stays the same. When it is the one that goes, the one after it takes its place.</summary>
    private static async Task<Results<NoContent, NotFound, ValidationProblem>> DeleteWeekAsync(
        Guid weekId, [CloseToNow] DateOnly today, ClaimsPrincipal user, WorkoutsDbContext db, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var person = await db.LockPersonAsync(user.GetId(), cancellationToken);
        var program = await LoadAsync(WithWeek(db, user, weekId), cancellationToken);
        if (program is null)
        {
            return TypedResults.NotFound();
        }

        if (program.Weeks.Count == 1)
        {
            return Refusals.Because("A program needs at least one week.");
        }

        await db.KeepTemplatesAsync(person.Id, cancellationToken);
        if (program.IsCurrent)
        {
            var current = FindCurrent(person, program.Weeks.Count, today);
            var place = program.Weeks.FindIndex(week => week.Id == weekId);
            await Rounds.MoveSoThatAsync(db, person, program.Weeks.Count, place < current ? current - 1 : current, today, cancellationToken);
        }

        await db.SaveChangesAsync(cancellationToken);
        await db.ProgramWeeks.Where(week => week.Id == weekId).ExecuteDeleteAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return TypedResults.NoContent();
    }

    /// <summary>Only for the current program. Switching to another one is up to SavedProgramEndpoints.</summary>
    private static async Task<Results<Ok<SavedWeek>, NotFound, ValidationProblem>> SetCurrentWeekAsync(
        CurrentWeekInput input, ClaimsPrincipal user, WorkoutsDbContext db, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var person = await db.LockPersonAsync(user.GetId(), cancellationToken);
        var weekId = input.WeekId!.Value;
        var program = await LoadAsync(WithWeek(db, user, weekId), cancellationToken);
        if (program is null)
        {
            return TypedResults.NotFound();
        }

        if (!program.IsCurrent)
        {
            return Refusals.Because("You have switched to another program. Reload this page to switch back.");
        }

        var place = program.Weeks.FindIndex(week => week.Id == weekId);
        await Rounds.MoveSoThatAsync(db, person, program.Weeks.Count, place, input.Today!.Value, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return TypedResults.Ok(new SavedWeek(weekId));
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
        if (!await WithWeek(db, user, weekId).AnyAsync(cancellationToken))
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
        var person = await db.LockPersonAsync(user.GetId(), cancellationToken);
        if (!await WithWeek(db, user, weekId).AnyAsync(cancellationToken))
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

    /// <summary>The workout days of a week. The movements are in the order of the day template, and null without numbers.</summary>
    internal static IEnumerable<(int Weekday, Guid DayId, IEnumerable<PlannedMovement?> Movements)> DaysOf(
        ProgramWeek week, Dictionary<Guid, List<Guid>> templates)
    {
        var planned = week.Movements.ToDictionary(movement => (movement.Weekday, movement.DayTemplateId, movement.MovementId, movement.Repeat));
        return week.Days.Where(day => templates.ContainsKey(day.DayTemplateId)).OrderBy(day => day.Weekday)
            .Select(day => (day.Weekday, day.DayTemplateId, CountRepeats(templates[day.DayTemplateId])
                .Select(movement => planned.GetValueOrDefault((day.Weekday, day.DayTemplateId, movement.Id, movement.Repeat)))));
    }

    private static MovementNumbers Describe(PlannedMovement? planned) => new(planned?.Sets,
        [.. (planned?.Targets ?? []).Select(TargetNumbers.From)]);

    internal static IQueryable<SavedProgram> Own(WorkoutsDbContext db, ClaimsPrincipal user)
    {
        var ownerId = user.GetId();
        return db.Programs.Where(program => program.OwnerId == ownerId);
    }

    private static IQueryable<SavedProgram> WithWeek(WorkoutsDbContext db, ClaimsPrincipal user, Guid weekId) =>
        Own(db, user).Where(program => program.Weeks.Any(week => week.Id == weekId));

    /// <summary>Programs with their weeks in order, and with the days and numbers in them.</summary>
    internal static IQueryable<SavedProgram> WithContents(IQueryable<SavedProgram> programs) => programs.AsNoTracking()
        .Include(program => program.Weeks.OrderBy(week => week.Id)).ThenInclude(week => week.Days)
        .Include(program => program.Weeks.OrderBy(week => week.Id)).ThenInclude(week => week.Movements)
        .AsSplitQuery();

    /// <summary>The movements of each of the person's day templates.</summary>
    internal static Task<Dictionary<Guid, List<Guid>>> LoadTemplatesAsync(
        WorkoutsDbContext db, Guid ownerId, CancellationToken cancellationToken) =>
        db.Days.Where(template => template.OwnerId == ownerId)
            .ToDictionaryAsync(template => template.Id, template => template.MovementIds, cancellationToken);

    /// <summary>Loads a program with its weeks in order, without what is in them.</summary>
    internal static Task<SavedProgram?> LoadAsync(IQueryable<SavedProgram> programs, CancellationToken cancellationToken) =>
        programs.AsNoTracking().Include(program => program.Weeks.OrderBy(week => week.Id)).SingleOrDefaultAsync(cancellationToken);

    /// <summary>The place of the week that this date is in, from 0. findPlace in web/src/program.ts counts the same way.</summary>
    internal static int FindCurrent(Person person, int weeks, DateOnly today)
    {
        var passed = (MondayOf(today).DayNumber - person.ProgramStart.DayNumber) / 7;
        return ((passed % weeks) + weeks) % weeks; // Also right for a start that is still to come.
    }

    internal static DateOnly MondayOf(DateOnly date) => date.AddDays(1 - WeekdayOf(date));

    /// <summary>From 1 for Monday to 7 for Sunday, as in <see cref="ProgramDay.Weekday"/>.</summary>
    internal static int WeekdayOf(DateOnly date) => ((int)date.DayOfWeek + 6) % 7 + 1;
}

public sealed record ProgramDayInput([Required] Guid? DayId);

/// <summary>
/// The start is a Monday on which the first week started. It moves when another week becomes the current one. Since is the day
/// the person switched to the program, or null when they never switched. Both only say something about the current program.
/// The person skipped every missed session until SkippedUntil, whichever program it was in. The changed dates
/// replace what the weeks say.
/// </summary>
public sealed record ProgramDetails(
    Guid Id, string Name, bool IsCurrent, bool UsesKilograms, DateOnly Start, DateOnly? Since, DateOnly? SkippedUntil,
    IReadOnlyList<ChangedDateDetails> ChangedDates, IReadOnlyList<WeekDetails> Weeks);

/// <summary>Only has the workout days. The others are rest days.</summary>
public sealed record WeekDetails(Guid Id, IReadOnlyList<ProgramDayDetails> Days);

/// <summary>The numbers are in the order of the movements in the day template.</summary>
public sealed record ProgramDayDetails(int Weekday, Guid DayId, IReadOnlyList<MovementNumbers> Numbers);

public sealed record SavedWeek(Guid Id);
