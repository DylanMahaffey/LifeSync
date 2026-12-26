using Recipes.Data;
using Recipes.Foods;

namespace Recipes;

/// <summary>Calculates the macros of one serving from the food and weight of each ingredient.</summary>
public static class MacroCalculator
{
    /// <summary>An optional ingredient with fewer calories than this in a serving, like a few herbs, isn't worth mentioning.</summary>
    private const int FewCalories = 5;

    /// <summary>Optional ingredients aren't counted, because the recipe also works without them. Null when it is too much to save.</summary>
    public static Macros? Calculate(IEnumerable<Ingredient> ingredients, int servings) =>
        Round(Add(ingredients.Where(ingredient => !ingredient.Optional)), servings);

    /// <summary>What a serving contains with each of the optional ingredients that make a difference, one at a time.</summary>
    public static IEnumerable<MacrosWith> CalculateOptional(Recipe recipe)
    {
        if (recipe.Servings is not { } servings)
        {
            yield break;
        }

        var counted = Add(recipe.Ingredients.Where(ingredient => !ingredient.Optional));
        foreach (var ingredient in recipe.Ingredients.Where(ingredient => ingredient.Optional))
        {
            var extra = Add([ingredient]);
            if (extra.Calories / servings > FewCalories && Round(counted + extra, servings) is { } macros)
            {
                yield return new(ingredient.Name, macros);
            }
        }
    }

    private static Total Add(IEnumerable<Ingredient> ingredients) =>
        ingredients.Aggregate(new Total(0, 0, 0, 0), (total, ingredient) => total + Contents(ingredient.Food));

    /// <summary>The weight is only empty for a food without any macros, like salt.</summary>
    private static Total Contents(IngredientFood? chosen)
    {
        var grams = chosen?.Grams ?? 0;
        return chosen?.Label is { } label ? new Total(label.Calories, label.Protein, label.Carbs, label.Fat) * (grams / label.Grams)
            : chosen?.Id is { } id && FoodSearch.Get(id) is { } food ? new Total(food.Calories, food.Protein, food.Carbs, food.Fat) * (grams / 100)
            : new(0, 0, 0, 0);
    }

    private static Macros? Round(Total total, int servings)
    {
        var calories = Math.Round(total.Calories / servings, MidpointRounding.AwayFromZero);
        var (protein, carbs, fat) = (RoundGrams(total.Protein), RoundGrams(total.Carbs), RoundGrams(total.Fat));
        return calories > MacrosInput.MostCalories || Math.Max(protein, Math.Max(carbs, fat)) > MacrosInput.MostGrams
            ? null
            : new() { Calories = (int)calories, Protein = protein, Carbs = carbs, Fat = fat };

        decimal RoundGrams(decimal grams) => Math.Round(grams / servings, 1, MidpointRounding.AwayFromZero);
    }

    /// <summary>Not rounded, so that many small amounts still add up.</summary>
    private sealed record Total(decimal Calories, decimal Protein, decimal Carbs, decimal Fat)
    {
        public static Total operator +(Total a, Total b) =>
            new(a.Calories + b.Calories, a.Protein + b.Protein, a.Carbs + b.Carbs, a.Fat + b.Fat);

        public static Total operator *(Total total, decimal times) =>
            new(total.Calories * times, total.Protein * times, total.Carbs * times, total.Fat * times);
    }
}

/// <summary>What one serving contains with an optional ingredient.</summary>
public sealed record MacrosWith(string Name, Macros Macros);
