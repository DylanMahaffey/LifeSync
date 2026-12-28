namespace Workouts.Data;

/// <summary>
/// A movement that someone has used, whether it came from the app's list or they typed it themselves. It is saved once for
/// each person, so that everything they do with it can be found by its ID.
/// </summary>
public class Movement
{
    public Guid Id { get; set; }

    /// <summary>The person's ID from the login server.</summary>
    public required Guid OwnerId { get; set; }

    public required string Name { get; set; }

    /// <summary>The name in small letters, so that "Bench press" and "Bench Press" are the same movement.</summary>
    public required string Key { get; set; }
}
