using System.Security.Claims;
using LifeSync;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Workouts.Data;

namespace Workouts;

/// <summary>Changes what someone does on one date, without changing their program.</summary>
public static class ChangedDateEndpoints
{
    // Other sites can't send this with someone's cookie: it only accepts JSON.
    public static void MapChangedDates(this IEndpointRouteBuilder app) =>
        app.MapPut("/api/program/dates/{date}", ChooseAsync).RequireAuthorization();

    /// <summary>
    /// Replaces an earlier change of the same date. Choosing what the program says undoes it, so that the date follows the
    /// program again. This decides that, and not the page, because the program can have changed after the page was opened.
    /// </summary>
    private static async Task<Results<Ok<ChangedDateDetails>, ValidationProblem>> ChooseAsync(
        [CanBeAhead] DateOnly date, ChangedDateInput input, ClaimsPrincipal user, WorkoutsDbContext db, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var person = await db.LockPersonAsync(user.GetId(), cancellationToken);
        var program = await ProgramEndpoints.LoadAsync(
            ProgramEndpoints.Own(db, user).Where(program => program.Id == input.ProgramId && program.IsCurrent), cancellationToken);
        if (program is null)
        {
            return Refusals.Because("You have switched to another program. Reload the page, and choose again.");
        }

        // Someone else's day template looks the same as one that doesn't exist.
        await db.KeepTemplatesAsync(person.Id, cancellationToken);
        if (input.DayId is { } dayId && !await db.Days.AnyAsync(day => day.Id == dayId && day.OwnerId == person.Id, cancellationToken))
        {
            return Refusals.Because("That day template has been deleted. Reload the page, and choose again.");
        }

        await db.ChangedDates.Where(changed => changed.ProgramId == program.Id && changed.Date == date)
            .ExecuteDeleteAsync(cancellationToken);
        var weekId = program.Weeks[ProgramEndpoints.FindCurrent(person, program.Weeks.Count, date)].Id;
        var weekday = date.DayNumber - ProgramEndpoints.MondayOf(date).DayNumber + 1;
        var inProgram = await db.ProgramDays.Where(day => day.WeekId == weekId && day.Weekday == weekday)
            .Select(day => (Guid?)day.DayTemplateId).SingleOrDefaultAsync(cancellationToken);
        if (input.DayId != inProgram)
        {
            db.Add(new ChangedDate { Id = Guid.CreateVersion7(), ProgramId = program.Id, Date = date, DayTemplateId = input.DayId });
            await db.SaveChangesAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return TypedResults.Ok(new ChangedDateDetails(date, input.DayId));
    }
}

/// <summary>The day template to do on a date, whatever the program says. Null for a rest day.</summary>
public sealed record ChangedDateDetails(DateOnly Date, Guid? DayId);
