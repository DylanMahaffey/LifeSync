namespace Workouts.Data;

/// <summary>
/// One week of someone's program. Everyone has at least one, from the first time they sign in. The weeks follow the order
/// in which they were added, which is the order of their IDs. After the last one, the first one starts again.
/// </summary>
public class ProgramWeek
{
    public Guid Id { get; set; }

    /// <summary>The person's ID from the login server. Only they can see it.</summary>
    public required Guid OwnerId { get; set; }

    /// <summary>The workout days. A day of the week that isn't stored is a rest day.</summary>
    public List<ProgramDay> Days { get; set; } = [];

    /// <summary>The numbers, also those for day templates that aren't on that day now.</summary>
    public List<PlannedMovement> Movements { get; set; } = [];
}
