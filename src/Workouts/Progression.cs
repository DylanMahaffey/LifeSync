using System.Text.Json.Serialization;
using Workouts.Data;

namespace Workouts;

/// <summary>What the logs say about a planned movement. How much to change, and what, is up to the person.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<Suggestion>))]
public enum Suggestion
{
    /// <summary>Every planned set reached its goal, every time.</summary>
    Up,

    /// <summary>Sets fell short of the lowest number that was planned, on more than one day.</summary>
    Down,
}

/// <summary>
/// The rules for suggestions. A movement is only compared with its own numbers, so they fit heavy sets of a few reps as
/// well as light sets of many. A movement with the same numbers on several days or in several weeks counts as one: all its
/// logs are taken together, and every place gets the same suggestion.
/// </summary>
public static class Progression
{
    private const decimal KilogramsPerPound = 0.45359237m;

    /// <summary>A weight shown in the other unit is rounded to a tenth, so it can be off by half of that.</summary>
    private const decimal Rounding = 0.05m;

    /// <summary>Whether this was logged with these numbers as its plan. Logs from before the numbers changed say nothing about them.</summary>
    public static bool IsFor(PlannedMovement planned, LoggedMovement logged) =>
        logged.MovementId == planned.MovementId && logged.PlannedSets == planned.Sets
        && logged.Targets.Select(TargetNumbers.From).SequenceEqual(planned.Targets.Select(TargetNumbers.From));

    /// <summary>
    /// Compares the numbers with the logs that were for them. Those from before the round only count when the movement was
    /// done on one day of the round, because one bad day says too little.
    /// </summary>
    public static Suggestion? Suggest(
        PlannedMovement planned, IReadOnlyList<(DateOnly Date, LoggedMovement Logged)> logs, DateOnly roundStart)
    {
        var done = logs.Where(log => log.Logged.Sets.Count > 0).ToList();
        var inRound = done.Where(log => log.Date >= roundStart).ToList();
        if (inRound.Count == 0 || planned.Targets.All(target => LowestOf(target) is null))
        {
            return null;
        }

        if (inRound.All(log => HasReached(planned, log.Logged)))
        {
            return Suggestion.Up;
        }

        if (inRound.DistinctBy(log => log.Date).Count() == 1)
        {
            var before = done.Except(inRound).Select(log => log.Date).DefaultIfEmpty().Max();
            inRound.AddRange(done.Where(log => log.Date == before));
        }

        var shortDays = inRound.Where(log => FellShort(planned, log.Logged)).DistinctBy(log => log.Date).Count();
        return shortDays > 1 ? Suggestion.Down : null;
    }

    private static bool HasReached(PlannedMovement planned, LoggedMovement logged)
    {
        var goals = GoalsFor(planned, logged);
        return logged.Sets.Count >= goals.Count && goals.Zip(logged.Sets).All(pair =>
        {
            var (goal, set) = pair;
            var highest = goal.RepsTo ?? LowestOf(goal);
            return (highest is null || AmountOf(set, goal) >= highest)
                && (goal.Weight is null || InKilograms(set) >= InKilograms(goal) - Rounding);
        });
    }

    /// <summary>A set with more weight than planned doesn't count, because fewer reps are to be expected then.</summary>
    private static bool FellShort(PlannedMovement planned, LoggedMovement logged) =>
        GoalsFor(planned, logged).Zip(logged.Sets).Any(pair =>
        {
            var (goal, set) = pair;
            return AmountOf(set, goal) < LowestOf(goal)
                && !(goal.Weight is not null && InKilograms(set) > InKilograms(goal) + Rounding);
        });

    /// <summary>The goal of each planned set. When the plan doesn't say how many, every set that was done counts.</summary>
    private static List<SetTarget> GoalsFor(PlannedMovement planned, LoggedMovement logged) => planned.Targets.Count > 1
        ? planned.Targets
        : [.. Enumerable.Repeat(planned.Targets[0], planned.Sets ?? logged.Sets.Count)];

    /// <summary>Null for a set without a goal in reps or time.</summary>
    private static int? LowestOf(SetTarget goal) => goal.Reps ?? goal.Seconds;

    /// <summary>What was done, counted in the same way as the goal. Null when it was counted in the other way.</summary>
    private static int? AmountOf(SetTarget set, SetTarget goal) => goal.Seconds is null ? set.Reps : set.Seconds;

    private static decimal? InKilograms(SetTarget set) => set.InKilograms ? set.Weight : set.Weight * KilogramsPerPound;
}
