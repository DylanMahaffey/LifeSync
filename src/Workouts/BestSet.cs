namespace Workouts;

/// <summary>The rule for which set was the best. It only looks at the numbers, and says nothing about what was planned.</summary>
public static class BestSet
{
    /// <summary>
    /// The highest rank is the best: the heaviest set, then the one with the most reps, or else the longest. Weights are
    /// compared as the person sees them, so that two sets that look equally heavy count as that.
    /// </summary>
    public static (decimal Weight, int Reps, int Seconds) RankOf(TargetNumbers set, bool usesKilograms) =>
        (set.Weight is { } weight ? Weights.Show(weight, set.InKilograms, usesKilograms) : 0, set.Reps ?? 0, set.Seconds ?? 0);
}
