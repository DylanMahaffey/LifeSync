using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using LifeSync;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Workouts.Data;

namespace Workouts;

/// <summary>Reads and changes the week that someone repeats. People only ever reach their own.</summary>
public static class ProgramEndpoints
{
    public static void MapProgram(this IEndpointRouteBuilder app)
    {
        var program = app.MapGroup("/api/program").RequireAuthorization();
        program.MapGet("/", ListAsync);

        // Other sites can't send either of these with someone's cookie: one only accepts JSON, the other is a DELETE.
        program.MapPut("/{weekday:int:range(1,7)}", ChooseAsync);
        program.MapDelete("/{weekday:int:range(1,7)}", RestAsync);
    }

    /// <summary>Only the workout days. The others are rest days.</summary>
    private static async Task<Ok<List<ProgramDayDetails>>> ListAsync(
        ClaimsPrincipal user, WorkoutsDbContext db, CancellationToken cancellationToken) =>
        TypedResults.Ok(await Own(db, user).OrderBy(day => day.Weekday)
            .Select(day => new ProgramDayDetails(day.Weekday, day.DayTemplateId)).ToListAsync(cancellationToken));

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

    private static IQueryable<ProgramDay> Own(WorkoutsDbContext db, ClaimsPrincipal user)
    {
        var ownerId = user.GetId();
        return db.ProgramDays.Where(day => day.OwnerId == ownerId);
    }
}

public sealed record ProgramDayInput([Required] Guid? DayId);

public sealed record ProgramDayDetails(int Weekday, Guid DayId);
