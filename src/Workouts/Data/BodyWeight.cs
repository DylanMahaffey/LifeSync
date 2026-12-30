namespace Workouts.Data;

/// <summary>
/// What someone weighed on a day. This is health data, so it is only stored after they agreed to that. There is at most one
/// for each day.
/// </summary>
public class BodyWeight
{
    public Guid Id { get; set; }

    /// <summary>The person's ID from the login server. Only they can see it.</summary>
    public required Guid OwnerId { get; set; }

    /// <summary>The day where the person was.</summary>
    public DateOnly Date { get; set; }

    /// <summary>In the unit that it was typed in.</summary>
    public decimal Weight { get; set; }

    public bool InKilograms { get; set; }
}
