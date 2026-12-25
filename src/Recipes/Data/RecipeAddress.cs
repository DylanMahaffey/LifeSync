namespace Recipes.Data;

/// <summary>
/// An address that leads to a recipe. A recipe keeps the addresses it had under earlier titles, so that shared links go
/// on working. No two recipes of one person can have the same one.
/// </summary>
public class RecipeAddress
{
    public required Guid OwnerId { get; set; }
    public required string Slug { get; set; }
    public required Guid RecipeId { get; set; }
    public Recipe? Recipe { get; set; }
}
