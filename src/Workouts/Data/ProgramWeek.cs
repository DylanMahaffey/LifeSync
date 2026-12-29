namespace Workouts.Data;

/// <summary>One week of a program. The order of the IDs is the order of the weeks.</summary>
public class ProgramWeek
{
    public Guid Id { get; set; }

    public Guid ProgramId { get; set; }

    /// <summary>The workout days. A day of the week that isn't stored is a rest day.</summary>
    public List<ProgramDay> Days { get; set; } = [];

    /// <summary>The numbers, also those for day templates that aren't on that day now.</summary>
    public List<PlannedMovement> Movements { get; set; } = [];

    /// <summary>A new week with the same days and numbers. It needs its days and movements to be loaded.</summary>
    public ProgramWeek Copy(Guid id) => new()
    {
        Id = id,
        Days = [.. Days.Select(day => new ProgramDay { Weekday = day.Weekday, DayTemplateId = day.DayTemplateId })],
        Movements = [.. Movements.Select(movement => new PlannedMovement
        {
            Weekday = movement.Weekday,
            DayTemplateId = movement.DayTemplateId,
            MovementId = movement.MovementId,
            Repeat = movement.Repeat,
            Sets = movement.Sets,
            Targets = movement.Targets,
        })],
    };
}
