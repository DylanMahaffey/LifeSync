namespace Recipes.Data;

/// <summary>Something that a person plans to eat on a date. The order of the IDs is the order in which they were added.</summary>
public class Meal
{
    public Guid Id { get; set; }

    /// <summary>The person's ID from the login server. Only they can see the meal.</summary>
    public required Guid OwnerId { get; set; }

    public required DateOnly Date { get; set; }

    /// <summary>Null when they didn't say what time.</summary>
    public TimeOnly? Time { get; set; }

    /// <summary>What they typed. A meal with a recipe shows the recipe's title instead, and only keeps this for when it is deleted.</summary>
    public required string Name { get; set; }

    public Guid? RecipeId { get; set; }
    public Recipe? Recipe { get; set; }
}
