using System.Security.Claims;
using LifeSync;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Workouts.Data;

namespace Workouts;

/// <summary>Lists, adds, renames and deletes programs, and switches between them. People only ever reach their own. What is in them is in ProgramEndpoints.</summary>
public static class SavedProgramEndpoints
{
    public const int MostPrograms = 50;

    public static void MapSavedPrograms(this IEndpointRouteBuilder app)
    {
        var programs = app.MapGroup("/api/programs").RequireAuthorization();
        programs.MapGet("/", ListAsync);

        // Other sites can't send any of these with someone's cookie: they only accept JSON, or are a DELETE.
        programs.MapPost("/", AddAsync);
        programs.MapPut("/{id:guid}", RenameAsync);
        programs.MapPut("/{id:guid}/current", SwitchAsync);
        programs.MapDelete("/{id:guid}", DeleteAsync);
    }

    // Version 7 IDs start with the time, so this is the order in which the programs were added.
    private static async Task<Ok<List<ProgramSummary>>> ListAsync(
        ClaimsPrincipal user, WorkoutsDbContext db, CancellationToken cancellationToken) =>
        TypedResults.Ok(await ProgramEndpoints.Own(db, user).OrderBy(program => program.Id).Select(program => new ProgramSummary(
            program.Id, program.Name, program.IsCurrent, program.Weeks.Count,
            program.Weeks.OrderBy(week => week.Id).First().Id,
            program.Weeks.SelectMany(week => week.Days).Select(day => day.DayTemplateId).Distinct().ToList()))
            .ToListAsync(cancellationToken));

    /// <summary>
    /// Adds a program next to the current one, and returns its first week. When it is already there, the answer got lost and
    /// they tried again, so it only gets the name that they sent now. A conflict means that the ID is someone else's.
    /// </summary>
    private static async Task<Results<Ok<SavedWeek>, Conflict, ValidationProblem>> AddAsync(
        NewProgramInput input, ClaimsPrincipal user, WorkoutsDbContext db, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var person = await db.LockPersonAsync(user.GetId(), cancellationToken);
        var (id, name) = (input.Id!.Value, input.Name!.Trim());
        var existing = await ProgramEndpoints.Own(db, user).Include(program => program.Weeks.OrderBy(week => week.Id))
            .SingleOrDefaultAsync(program => program.Id == id, cancellationToken);
        if (existing is not null)
        {
            existing.Name = name;
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return TypedResults.Ok(new SavedWeek(existing.Weeks[0].Id));
        }

        if (await ProgramEndpoints.Own(db, user).CountAsync(cancellationToken) >= MostPrograms)
        {
            return Refusals.Because($"You can have up to {MostPrograms} programs.");
        }

        List<ProgramWeek> weeks = [new()];
        if (input.CopyOf is { } copyOf)
        {
            await db.KeepTemplatesAsync(person.Id, cancellationToken);
            weeks = await ProgramEndpoints.Own(db, user).Where(program => program.Id == copyOf).SelectMany(program => program.Weeks)
                .OrderBy(week => week.Id).Include(week => week.Days).Include(week => week.Movements)
                .AsNoTracking().AsSplitQuery().ToListAsync(cancellationToken);
            if (weeks.Count == 0)
            {
                return Refusals.Because("The program to copy has been deleted.");
            }
        }

        // IDs from the same millisecond are in no order, so each week gets a millisecond of its own. They are in the past, so
        // that a week that is added later always comes last.
        var start = DateTimeOffset.UtcNow.AddMilliseconds(-weeks.Count);
        var added = new SavedProgram
        {
            Id = id,
            OwnerId = person.Id,
            Name = name,
            Weeks = [.. weeks.Select((week, index) => week.Copy(Guid.CreateVersion7(start.AddMilliseconds(index))))],
        };
        db.Add(added);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return TypedResults.Ok(new SavedWeek(added.Weeks[0].Id));
        }
        catch (DbUpdateException failure) when (WorkoutsDbContext.IsConflict(failure))
        {
            return TypedResults.Conflict();
        }
    }

    // Someone else's program looks the same as one that doesn't exist.
    private static async Task<Results<Ok<ProgramInput>, NotFound>> RenameAsync(
        Guid id, ProgramInput input, ClaimsPrincipal user, WorkoutsDbContext db, CancellationToken cancellationToken)
    {
        var name = input.Name!.Trim();
        var renamed = await ProgramEndpoints.Own(db, user).Where(program => program.Id == id)
            .ExecuteUpdateAsync(program => program.SetProperty(p => p.Name, name), cancellationToken);
        return renamed == 0 ? TypedResults.NotFound() : TypedResults.Ok(new ProgramInput(name));
    }

    /// <summary>Starts a program with its first week, and returns that week. The current program just goes on.</summary>
    private static async Task<Results<Ok<SavedWeek>, NotFound>> SwitchAsync(
        Guid id, SwitchInput input, ClaimsPrincipal user, WorkoutsDbContext db, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var person = await db.LockPersonAsync(user.GetId(), cancellationToken);
        var program = await ProgramEndpoints.LoadAsync(
            ProgramEndpoints.Own(db, user).Where(program => program.Id == id), cancellationToken);
        if (program is null)
        {
            return TypedResults.NotFound();
        }

        if (!program.IsCurrent)
        {
            // One after the other, because there can't be two current programs, not even for a moment.
            await ProgramEndpoints.Own(db, user).Where(other => other.IsCurrent)
                .ExecuteUpdateAsync(other => other.SetProperty(p => p.IsCurrent, false), cancellationToken);
            await db.Programs.Where(chosen => chosen.Id == id)
                .ExecuteUpdateAsync(chosen => chosen.SetProperty(p => p.IsCurrent, true), cancellationToken);
            Rounds.Start(person, input.Today!.Value);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }

        return TypedResults.Ok(new SavedWeek(program.Weeks[0].Id));
    }

    private static async Task<Results<NoContent, NotFound, ValidationProblem>> DeleteAsync(
        Guid id, ClaimsPrincipal user, WorkoutsDbContext db, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var person = await db.LockPersonAsync(user.GetId(), cancellationToken);
        var program = await ProgramEndpoints.Own(db, user).AsNoTracking().SingleOrDefaultAsync(program => program.Id == id, cancellationToken);
        if (program is null)
        {
            return TypedResults.NotFound();
        }

        if (program.IsCurrent)
        {
            return Refusals.Because("It is your current program. Switch to another one first.");
        }

        await db.KeepTemplatesAsync(person.Id, cancellationToken);
        await db.Programs.Where(program => program.Id == id).ExecuteDeleteAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return TypedResults.NoContent();
    }
}

/// <summary>What the list shows of a program. The day templates are those in any of its weeks.</summary>
public sealed record ProgramSummary(
    Guid Id, string Name, bool IsCurrent, int Weeks, Guid FirstWeekId, IReadOnlyList<Guid> DayIds);
