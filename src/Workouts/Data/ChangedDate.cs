namespace Workouts.Data;

/// <summary>What someone does on one date instead of what their program says. The program itself stays the same.</summary>
public class ChangedDate
{
    public Guid Id { get; set; }

    public required Guid ProgramId { get; set; }

    public required DateOnly Date { get; set; }

    /// <summary>Null for a rest day.</summary>
    public Guid? DayTemplateId { get; set; }
}
