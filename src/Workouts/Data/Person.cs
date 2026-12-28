namespace Workouts.Data;

/// <summary>Someone who has signed in to this app. The login server decides both values, and this is a copy.</summary>
public class Person
{
    public required Guid Id { get; set; }

    public required string Username { get; set; }
}
