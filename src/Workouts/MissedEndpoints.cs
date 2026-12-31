using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using LifeSync;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Workouts.Data;

namespace Workouts;

/// <summary>Remembers which missed sessions someone skipped. web/src/missed.ts finds them, because only the page knows which day it is.</summary>
public static class MissedEndpoints
{
    // Other sites can't send this with someone's cookie: it only accepts JSON.
    public static void MapMissed(this IEndpointRouteBuilder app) =>
        app.MapPut("/api/program/skipped", SkipAsync).RequireAuthorization();

    /// <summary>
    /// Skips the missed sessions of a day and of every day before it. A page that was left open can still send an older day,
    /// which changes nothing.
    /// </summary>
    private static async Task<NoContent> SkipAsync(
        SkipInput input, ClaimsPrincipal user, WorkoutsDbContext db, CancellationToken cancellationToken)
    {
        var ownerId = user.GetId();
        await db.People.Where(person => person.Id == ownerId && !(person.SkippedUntil >= input.Until))
            .ExecuteUpdateAsync(person => person.SetProperty(p => p.SkippedUntil, input.Until), cancellationToken);
        return TypedResults.NoContent();
    }
}

/// <summary>The last day to skip. One that isn't over yet would also hide sessions that are missed later.</summary>
public sealed record SkipInput([Required, NotTooOld, CanBeOver] DateOnly? Until);
