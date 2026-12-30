using System.ComponentModel.DataAnnotations;
using LifeSync;
using Recipes.Data;
using Recipes.Foods;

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
    /// Checks what attributes don't reach: missing items in the lists, the length of each tag and step, macros without a
    /// number of servings, and whether macros can be calculated.
    /// </summary>
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if ((Macros is not null || IsCalculated) && Servings is null)
        {
            yield return new("Macros are for one serving, so they need the number of servings.", [nameof(Servings)]);
        }

        if (Ingredients!.Any(ingredient => ingredient is null))
        {
            yield return new("An ingredient is missing.", [nameof(Ingredients)]);
        }

        else if (IsCalculated && FindCalculationProblem() is { } problem)
        {
            yield return new(problem, [nameof(Ingredients)]);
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

    /// <summary>Whether the macros come from the ingredients, and not from what was typed in.</summary>
    private bool IsCalculated => Ingredients!.Any(ingredient => ingredient?.Food is not null);

    private string? FindCalculationProblem()
    {
        var counted = Ingredients!.Where(ingredient => !ingredient.Optional).ToList();
        return Macros is not null ? "Macros are either typed in or calculated, not both."
            : counted.Count == 0 || counted.Any(ingredient => ingredient.Food is null)
                ? "To calculate macros, every ingredient that isn't optional needs a food, or servings of a linked recipe."
            : Servings is { } servings && !MacroCalculator.Fits(Ingredients!.Select(ingredient => ingredient.ToIngredient()), servings) ? "The calculated macros are too high. Check the weights and the number of servings."
            : null;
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

/// <summary>A recipe to add. The page sends the same ID when it tries again, so that the recipe isn't added twice.</summary>
public sealed record NewRecipe([Required, NewId] Guid? Id, [Required] RecipeInput? Recipe);

/// <summary>An edited recipe, and when the version that was edited had been saved.</summary>
public sealed record RecipeEdit([Required] DateTimeOffset? UpdatedAtUtc, [Required] RecipeInput? Recipe);

public record MacrosInput(
    [Required, Range(0, MacrosInput.MostCalories)] int? Calories,
    [Required, Range(typeof(decimal), "0", MacrosInput.MostGramsText)] decimal? Protein,
    [Required, Range(typeof(decimal), "0", MacrosInput.MostGramsText)] decimal? Carbs,
    [Required, Range(typeof(decimal), "0", MacrosInput.MostGramsText)] decimal? Fat)
{
    public const int MostCalories = 10_000;
    public const int MostGrams = 1000;
    private const string MostGramsText = "1000"; // Text, because a range of numbers rounds before it checks.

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
    [Required, StringLength(200)] string? Name,
    IngredientFoodInput? Food,
    Guid? LinkedRecipeId) : IValidatableObject
{
    private bool HasAmountText => !string.IsNullOrWhiteSpace(AmountText);

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        var isExact = Amount is not null || Unit is not null;
        if ((isExact && (HasAmountText || ToTaste)) || (HasAmountText && ToTaste))
        {
            yield return new("An ingredient can only have one kind of amount.", [nameof(Amount)]);
        }

        if (Food?.Servings is not null && LinkedRecipeId is null)
        {
            yield return new("Only an ingredient that links to a recipe can have servings.", [nameof(Food)]);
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
        Food = Food?.ToFood(),
        LinkedRecipeId = LinkedRecipeId,
    };
}

/// <summary>What the label of a food says about one serving of that food, and what that serving weighs.</summary>
public sealed record FoodLabelInput(
    [Required, Range(typeof(decimal), "0.1", "10000", ParseLimitsInInvariantCulture = true)] decimal? Grams,
    int? Calories,
    decimal? Protein,
    decimal? Carbs,
    decimal? Fat) : MacrosInput(Calories, Protein, Carbs, Fat)
{
    public FoodLabel ToLabel() => new()
    {
        Grams = Grams!.Value,
        Calories = Calories!.Value,
        Protein = Protein!.Value,
        Carbs = Carbs!.Value,
        Fat = Fat!.Value,
    };
}

/// <summary>A food from the USDA's data by its ID, or else what its label says, or servings of the linked recipe.</summary>
public sealed record IngredientFoodInput(
    int? Id,
    FoodLabelInput? Label,
    [Range(typeof(decimal), "0.01", "100000", ParseLimitsInInvariantCulture = true)] decimal? Grams,
    [Range(typeof(decimal), "0.001", "99999", ParseLimitsInInvariantCulture = true)] decimal? Servings) : IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Servings is not null)
        {
            if (Id is not null || Label is not null || Grams is not null)
            {
                yield return new("An ingredient needs either a food or servings, not both.", [nameof(Servings)]);
            }

            yield break;
        }

        var food = Id is { } id ? FoodSearch.Get(id) : null;
        if (Label is null ? food is null : Id is not null)
        {
            yield return new("An ingredient needs either a food that exists or a label.", [nameof(Id)]);
        }
        else if (Grams is null && food?.HasMacros() != false)
        {
            yield return new("A food with macros needs a weight.", [nameof(Grams)]);
        }
    }

    public IngredientFood ToFood() => new() { Id = Id, Label = Label?.ToLabel(), Grams = Grams, Servings = Servings };
}
