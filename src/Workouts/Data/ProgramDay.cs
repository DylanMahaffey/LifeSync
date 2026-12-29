namespace Workouts.Data;

/// <summary>
/// The day template that someone does on one day of a week in their program.
/// </summary>
public class ProgramDay
{
    public Guid Id { get; set; }

    public Guid WeekId { get; set; }

    /// <summary>From 1 for Monday to 7 for Sunday.</summary>
    public required int Weekday { get; set; }

    public required Guid DayTemplateId { get; set; }
}
