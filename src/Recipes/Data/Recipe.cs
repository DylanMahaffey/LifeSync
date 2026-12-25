namespace Recipes.Data;

public class Recipe
{
    public Guid Id { get; set; }

    /// <summary>The person's ID from the login server. Only they can see the recipe.</summary>
    public required Guid OwnerId { get; set; }

    public required string Title { get; set; }

    /// <summary>The last part of its current web address, made from the title.</summary>
    public string Slug { get; set; } = "";

    public string? Description { get; set; }
    public required Taste Taste { get; set; }
    public required Method Method { get; set; }
    public Cuisine? Cuisine { get; set; }

    /// <summary>How many people it feeds. A recipe without this can't be scaled.</summary>
    public int? Servings { get; set; }

    public List<Ingredient> Ingredients { get; set; } = [];
    public List<string> Steps { get; set; } = [];
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
}

/// <summary>Has an exact amount, an amount in words, "to taste", or none of them. Only exact amounts can be scaled.</summary>
public class Ingredient
{
    public decimal? Amount { get; set; }

    /// <summary>Empty for something that is counted, like "3 eggs".</summary>
    public Unit? Unit { get; set; }

    /// <summary>An amount in the person's own words, like "a handful".</summary>
    public string? AmountText { get; set; }

    public bool ToTaste { get; set; }

    /// <summary>Whether the recipe also works without it.</summary>
    public bool Optional { get; set; }

    public required string Name { get; set; }
}

// The database and the pages use these names, so renaming one needs a migration. Adding one doesn't.

public enum Taste { Sweet, Savory, Both }

public enum Method { Cooking, Baking, Both }

public enum Cuisine
{
    African, American, British, Caribbean, Chinese, EasternEuropean, French, German, Greek, Indian, Italian, Japanese,
    Korean, LatinAmerican, Mediterranean, Mexican, MiddleEastern, Nordic, Spanish, Thai, Vietnamese, Other,
}

public enum Unit
{
    Teaspoon, Tablespoon, FluidOunce, Cup, Pint, Quart, Milliliter, Liter, Gram, Kilogram, Ounce, Pound, Pinch, Clove,
    Slice, Can, Package,
}
