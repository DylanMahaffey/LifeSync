namespace Workouts.Data;

/// <summary>
/// The day template that someone does on one day of the week. The week repeats until it is changed. A day of the week that
/// isn't stored is a rest day.
/// </summary>
public class ProgramDay
{
    public Guid Id { get; set; }

    /// <summary>The person's ID from the login server. Only they can see it.</summary>
    public required Guid OwnerId { get; set; }

    /// <summary>From 1 for Monday to 7 for Sunday.</summary>
    public required int Weekday { get; set; }

    public required Guid DayTemplateId { get; set; }
}
