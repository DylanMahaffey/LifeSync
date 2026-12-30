namespace Workouts;

/// <summary>What is saved gets the time as its version, so that a page with an older version can't undo a change.</summary>
internal static class Versions
{
    /// <summary>
    /// PostgreSQL keeps microseconds. Without rounding, the version in an answer wouldn't be the one that is stored.
    /// </summary>
    public static DateTime Now()
    {
        var now = DateTime.UtcNow;
        return now.AddTicks(-(now.Ticks % TimeSpan.TicksPerMicrosecond));
    }
}
