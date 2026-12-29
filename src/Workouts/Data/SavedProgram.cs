namespace Workouts.Data;

/// <summary>
/// A program that someone made. Everyone has at least one, from the first time they sign in, and exactly one of them is the
/// current one. That one says what they do on each date.
/// </summary>
public class SavedProgram
{
    public Guid Id { get; set; }

    /// <summary>The person's ID from the login server. Only they can see it.</summary>
    public required Guid OwnerId { get; set; }

    public required string Name { get; set; }

    public bool IsCurrent { get; set; }

    /// <summary>At least one. They follow the order of their IDs. After the last one, the first one starts again.</summary>
    public List<ProgramWeek> Weeks { get; set; } = [];
}
