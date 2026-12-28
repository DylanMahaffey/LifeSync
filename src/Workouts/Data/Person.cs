namespace Workouts.Data;

/// <summary>Someone who has signed in to this app. The login server decides the ID and the username, and these are copies.</summary>
public class Person
{
    public required Guid Id { get; set; }

    public required string Username { get; set; }

    /// <summary>Whether weights are shown in kilograms, and not in pounds.</summary>
    public bool UsesKilograms { get; set; }
}
