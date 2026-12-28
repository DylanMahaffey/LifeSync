namespace Workouts.Data;

/// <summary>
/// What someone wants to do for one movement on one day of the week. It belongs to the weekday and the day template
/// together, so it is still there when the day is a rest day for a while, or has another template.
/// </summary>
public class PlannedMovement
{
    public Guid Id { get; set; }

    /// <summary>The person's ID from the login server. Only they can see it.</summary>
    public required Guid OwnerId { get; set; }

    /// <summary>From 1 for Monday to 7 for Sunday.</summary>
    public required int Weekday { get; set; }

    public required Guid DayTemplateId { get; set; }

    public required Guid MovementId { get; set; }

    /// <summary>How often the same movement comes earlier in the day template. 0 for nearly all of them.</summary>
    public required int Repeat { get; set; }

    /// <summary>How many sets to do. Null when the person didn't say.</summary>
    public int? Sets { get; set; }

    /// <summary>Empty without a target, one that counts for every set, or else one for each set.</summary>
    public List<SetTarget> Targets { get; set; } = [];
}

/// <summary>What to do in a set. Each part can be left out.</summary>
public class SetTarget
{
    /// <summary>How many reps to do. The lowest number, when it is a range.</summary>
    public int? Reps { get; set; }

    /// <summary>The highest number of reps in a range such as 8 to 12. Null when there is only one number.</summary>
    public int? RepsTo { get; set; }

    /// <summary>How long to go on, for movements that aren't counted in reps.</summary>
    public int? Seconds { get; set; }

    /// <summary>As it was typed, in the unit of that moment. So changing units back and forth never changes it.</summary>
    public decimal? Weight { get; set; }

    public bool InKilograms { get; set; }
}
