namespace Workouts.Data;

/// <summary>A workout day that can be used again, such as "Push A". Sets, reps and weights aren't part of it.</summary>
public class DayTemplate
{
    public Guid Id { get; set; }

    /// <summary>The person's ID from the login server. Only they can see it.</summary>
    public required Guid OwnerId { get; set; }

    public required string Title { get; set; }

    /// <summary>The <see cref="Movement"/>s in order. The same one can be there more than once.</summary>
    public List<Guid> MovementIds { get; set; } = [];

    public DateTime UpdatedAtUtc { get; set; }
}
