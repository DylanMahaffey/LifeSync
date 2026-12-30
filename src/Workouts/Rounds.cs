using Microsoft.EntityFrameworkCore;
using Workouts.Data;

namespace Workouts;

/// <summary>A round is every week of a program once. The end is the first day after it.</summary>
internal sealed record Round(DateOnly Start, DateOnly End);

/// <summary>Finds the last finished round of the current program, and remembers it when the weeks of the program move.</summary>
internal static class Rounds
{
    /// <summary>
    /// The last finished round with a workout, so that a break doesn't lose what the logs say. A round that began halfway,
    /// because the person chose another week, only has the days that are its own. Null when there is no such round.
    /// </summary>
    public static async Task<Round?> FindLastAsync(
        WorkoutsDbContext db, Person person, int weeks, DateOnly today, CancellationToken cancellationToken)
    {
        var days = weeks * 7;
        var first = person.ProgramStart.DayNumber;
        var finished = Math.Max((ProgramEndpoints.MondayOf(today).DayNumber - first) / days, 0);
        var from = Latest(person.ProgramStart, person.LogsCountFrom, person.LastRoundEnd);
        var to = person.ProgramStart.AddDays(finished * days);
        var last = await db.Workouts
            .Where(workout => workout.OwnerId == person.Id && workout.IsFinished && workout.Date >= from && workout.Date < to)
            .MaxAsync(workout => (DateOnly?)workout.Date, cancellationToken);
        if (last is { } date)
        {
            var start = date.AddDays(-((date.DayNumber - first) % days));
            return new(Latest(start, from), start.AddDays(days));
        }

        return person is { LastRoundStart: { } lastStart, LastRoundEnd: { } lastEnd } ? new(lastStart, lastEnd) : null;
    }

    /// <summary>Starts a program now, with its first week. What was logged before today was for another one.</summary>
    public static void Start(Person person, DateOnly today)
    {
        person.ProgramStart = ProgramEndpoints.MondayOf(today);
        person.LogsCountFrom = today;
        (person.LastRoundStart, person.LastRoundEnd) = (null, null);
    }

    /// <summary>
    /// Changes when the program started, so that the week at this place is the current one. Rounds are counted from then, so
    /// this first remembers the last one. The number of weeks is the one from before the change. When nothing was logged in
    /// the last round yet, logging it afterwards doesn't bring that round back.
    /// </summary>
    public static async Task MoveSoThatAsync(
        WorkoutsDbContext db, Person person, int weeks, int current, DateOnly today, CancellationToken cancellationToken)
    {
        if (await FindLastAsync(db, person, weeks, today, cancellationToken) is { } last)
        {
            (person.LastRoundStart, person.LastRoundEnd) = (last.Start, last.End);
        }

        person.ProgramStart = ProgramEndpoints.MondayOf(today).AddDays(-7 * current);
    }

    public static DateOnly Latest(DateOnly date, params DateOnly?[] others) =>
        others.Aggregate(date, (latest, other) => other > latest ? other.Value : latest);
}
