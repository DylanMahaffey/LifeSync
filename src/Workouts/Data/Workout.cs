namespace Workouts.Data;

/// <summary>
/// What someone really did on a day. It is a copy of its own, so later changes to a day template or to the program don't
/// change it.
/// </summary>
public class Workout
{
    public Guid Id { get; set; }

    /// <summary>The person's ID from the login server. Only they can see it.</summary>
    public required Guid OwnerId { get; set; }

    /// <summary>The day it was done, where the person was.</summary>
    public DateOnly Date { get; set; }

    public string Title { get; set; } = "";

    /// <summary>False while the person is still logging sets. They can have one such workout at a time.</summary>
    public bool IsFinished { get; set; }

    public DateTime UpdatedAtUtc { get; set; }

    public List<LoggedMovement> Movements { get; set; } = [];
}

/// <summary>One movement of a workout: what was planned, and what was done.</summary>
public class LoggedMovement
{
    public Guid Id { get; set; }

    public Guid WorkoutId { get; set; }

    /// <summary>The place in the workout, from 0.</summary>
    public required int Position { get; set; }

    public required Guid MovementId { get; set; }

    /// <summary>The same as <see cref="PlannedMovement.Sets"/>, as it was when the workout began.</summary>
    public int? PlannedSets { get; set; }

    /// <summary>The same as <see cref="PlannedMovement.Targets"/>, as it was when the workout began.</summary>
    public List<SetTarget> Targets { get; set; } = [];

    /// <summary>The sets that were done, in order. Each has reps or a time, and never a range. Empty when it was skipped.</summary>
    public List<SetTarget> Sets { get; set; } = [];
}
