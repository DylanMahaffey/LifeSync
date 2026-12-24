namespace Recipes.Data;

/// <summary>Someone who has signed in to this app. The login server decides both values, and this is a copy.</summary>
public class Person
{
    public required Guid Id { get; set; }

    /// <summary>The first part of the address of each of their recipes.</summary>
    public required string Username { get; set; }
}
