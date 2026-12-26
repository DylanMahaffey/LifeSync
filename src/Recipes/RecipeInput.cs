using System.ComponentModel.DataAnnotations;
using Recipes.Data;

namespace Recipes;

/// <summary>What the form sends. The limits are far above what a real recipe needs.</summary>
public sealed record RecipeInput(
    [Required, StringLength(RecipeInput.TitleLength)] string? Title,
    [StringLength(RecipeInput.DescriptionLength)] string? Description,
    [Required, MaxLength(RecipeInput.MostTags)] IReadOnlyList<string>? Tags,
    [Range(1, 1000)] int? Servings,
    MacrosInput? Macros,
    [Required, MaxLength(RecipeInput.ListLength)] IReadOnlyList<IngredientInput>? Ingredients,
    [Required, MaxLength(RecipeInput.ListLength)] IReadOnlyList<string>? Steps) : IValidatableObject
{
    public const int TitleLength = 200;
    public const int DescriptionLength = 2000;
    public const int MostTags = 20;
    public const int TagLength = 30;
    public const int StepLength = 2000;
    public const int ListLength = 100;

    /// <summary>
    /// Checks what attributes don't reach: missing items in the lists, the length of each tag and step, and macros without
    /// a number of servings.
    /// </summary>
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Macros is not null && Servings is null)
        {
            yield return new("Macros are for one serving, so they need the number of servings.", [nameof(Servings)]);
        }

        if (Ingredients!.Any(ingredient => ingredient is null))
        {
            yield return new("An ingredient is missing.", [nameof(Ingredients)]);
        }

        if (Tags!.Any(tag => string.IsNullOrWhiteSpace(tag) || tag.Length > TagLength))
        {
            yield return new($"Each tag needs 1 to {TagLength} characters.", [nameof(Tags)]);
        }

        if (Steps!.Any(step => string.IsNullOrWhiteSpace(step) || step.Length > StepLength))
        {
            yield return new($"Each step needs 1 to {StepLength} characters.", [nameof(Steps)]);
        }
    }

    public Recipe ToRecipe(Guid ownerId)
    {
        var recipe = new Recipe { OwnerId = ownerId, Title = Title! };
        CopyTo(recipe);
        return recipe;
    }

    /// <summary>Replaces everything that a person can change in a recipe.</summary>
    public void CopyTo(Recipe recipe)
    {
        recipe.Title = Title!.Trim();
        recipe.Description = string.IsNullOrWhiteSpace(Description) ? null : Description.Trim();
        recipe.Tags = [.. Tags!.Select(tag => tag.Trim()).Distinct(StringComparer.OrdinalIgnoreCase)];
        recipe.Servings = Servings;
        recipe.Macros = Macros?.ToMacros();
        recipe.Ingredients = [.. Ingredients!.Select(ingredient => ingredient.ToIngredient())];
        recipe.Steps = [.. Steps!.Select(step => step.Trim())];
    }
}

/// <summary>An edited recipe, and when the version that was edited had been saved.</summary>
public sealed record RecipeEdit([Required] DateTimeOffset? UpdatedAtUtc, [Required] RecipeInput? Recipe);

public sealed record MacrosInput(
    [Required, Range(0, 10_000)] int? Calories,
    [Required, Range(typeof(decimal), "0", MacrosInput.MostGrams)] decimal? Protein,
    [Required, Range(typeof(decimal), "0", MacrosInput.MostGrams)] decimal? Carbs,
    [Required, Range(typeof(decimal), "0", MacrosInput.MostGrams)] decimal? Fat)
{
    public const string MostGrams = "1000"; // Text, because a range of numbers rounds before it checks.

    public Macros ToMacros() => new()
    {
        Calories = Calories!.Value,
        Protein = Protein!.Value,
        Carbs = Carbs!.Value,
        Fat = Fat!.Value,
    };
}

public sealed record IngredientInput(
    [Range(typeof(decimal), "0.001", "99999", ParseLimitsInInvariantCulture = true)] decimal? Amount,
    Unit? Unit,
    [StringLength(100)] string? AmountText,
    bool ToTaste,
    bool Optional,
    [Required, StringLength(200)] string? Name) : IValidatableObject
{
    private bool HasAmountText => !string.IsNullOrWhiteSpace(AmountText);

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        var isExact = Amount is not null || Unit is not null;
        if ((isExact && (HasAmountText || ToTaste)) || (HasAmountText && ToTaste))
        {
            yield return new("An ingredient can only have one kind of amount.", [nameof(Amount)]);
        }
    }

    public Ingredient ToIngredient() => new()
    {
        Amount = Amount,
        Unit = Unit,
        AmountText = HasAmountText ? AmountText!.Trim() : null,
        ToTaste = ToTaste,
        Optional = Optional,
        Name = Name!.Trim(),
    };
}
