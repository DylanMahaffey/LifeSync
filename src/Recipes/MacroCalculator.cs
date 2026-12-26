using Recipes.Data;
using Recipes.Foods;

namespace Recipes;

/// <summary>
/// Calculates the macros of one serving from the food and weight of each ingredient, or from the servings of the recipe that
/// it links to. This happens each time a recipe is opened, because the linked recipes can change.
/// </summary>
public static class MacroCalculator
{
    /// <summary>An optional ingredient with fewer calories than this in a serving, like a few herbs, isn't worth mentioning.</summary>
    private const int FewCalories = 5;

    private const string TooHigh = "They can't be calculated, because they are too high. Check the weights and the numbers of servings.";

    /// <summary>Whether the macros come from the ingredients, and not from what was typed in.</summary>
    public static bool IsCalculated(this Recipe recipe) => recipe.Ingredients.Exists(ingredient => ingredient.Food is not null);

    /// <summary>Whether the foods aren't more than can be shown. Doesn't look at linked recipes, which can still change.</summary>
    public static bool Fits(IEnumerable<Ingredient> ingredients, int servings) =>
        Round(Add(Counted(ingredients).Where(ingredient => ingredient.Food?.Servings is null), []).Total, servings) is not null;

    /// <summary>The macros of a recipe, given all recipes of its owner by their ID.</summary>
    public static CalculatedMacros Calculate(Recipe recipe, IReadOnlyDictionary<Guid, Recipe> own)
    {
        if (!recipe.IsCalculated() || recipe.Servings is not { } servings)
        {
            return new(recipe.Macros, [], null);
        }

        var linked = CalculateLinked(recipe, own);
        var counted = Add(Counted(recipe.Ingredients), linked);
        if (counted.Problem is not null)
        {
            return new(null, [], $"They can't be calculated, because {counted.Problem}.");
        }

        return Round(counted.Total, servings) is { } macros
            ? new(macros, [.. CalculateOptional(recipe, servings, counted.Total, linked)], null)
            : new(null, [], TooHigh);
    }

    /// <summary>What a serving contains with each of the optional ingredients that make a difference, one at a time.</summary>
    private static IEnumerable<MacrosWith> CalculateOptional(
        Recipe recipe, int servings, Total counted, Dictionary<Guid, Contents> linked)
    {
        foreach (var ingredient in recipe.Ingredients.Where(ingredient => ingredient.Optional))
        {
            var extra = Add([ingredient], linked);
            if (extra.Problem is null && extra.Total.Calories / servings > FewCalories
                && Round(counted + extra.Total, servings) is { } macros)
            {
                yield return new(ingredient.Name, macros);
            }
        }
    }

    /// <summary>
    /// What one serving contains of each recipe that this one needs, also through others. Works out each recipe once, after
    /// those that it needs itself. Doesn't call itself, because a very long chain of recipes would crash the server.
    /// </summary>
    private static Dictionary<Guid, Contents> CalculateLinked(Recipe recipe, IReadOnlyDictionary<Guid, Recipe> own)
    {
        var done = new Dictionary<Guid, Contents>();
        var started = new HashSet<Guid>();
        var next = new Stack<Recipe>(Needed(recipe.Ingredients));
        while (next.TryPeek(out var linked))
        {
            if (started.Add(linked.Id) && linked.IsCalculated())
            {
                foreach (var needed in Needed(Counted(linked.Ingredients)).Where(needed => !started.Contains(needed.Id)))
                {
                    next.Push(needed);
                }
            }
            else
            {
                next.Pop();
                done.TryAdd(linked.Id, OneServing(linked, done));
            }
        }

        return done;

        IEnumerable<Recipe> Needed(IEnumerable<Ingredient> ingredients) =>
            ingredients.Where(ingredient => ingredient.Food?.Servings is not null)
                .Select(ingredient => ingredient.LinkedRecipeId is { } id ? own.GetValueOrDefault(id) : null).OfType<Recipe>();
    }

    private static Contents OneServing(Recipe recipe, Dictionary<Guid, Contents> linked)
    {
        if (recipe.IsCalculated() && recipe.Servings is { } servings)
        {
            var (total, problem) = Add(Counted(recipe.Ingredients), linked);
            return problem is not null ? new(Total.Nothing, $"\"{recipe.Title}\" has none: {problem}")
                : Round(total, servings) is null ? new(Total.Nothing, $"those of \"{recipe.Title}\" are too high") // Or they could grow without limit.
                : new(total * (1m / servings), null);
        }

        return recipe.Macros is { } typed
            ? new(new(typed.Calories, typed.Protein, typed.Carbs, typed.Fat), null)
            : new(Total.Nothing, $"\"{recipe.Title}\" has no macros");
    }

    /// <summary>Optional ingredients aren't counted, because the recipe also works without them.</summary>
    private static IEnumerable<Ingredient> Counted(IEnumerable<Ingredient> ingredients) =>
        ingredients.Where(ingredient => !ingredient.Optional);

    /// <summary>Adds up the ingredients, or says what is wrong with the first that can't be counted.</summary>
    private static Contents Add(IEnumerable<Ingredient> ingredients, Dictionary<Guid, Contents> linked)
    {
        var total = Total.Nothing;
        foreach (var ingredient in ingredients)
        {
            if (ingredient.Food?.Servings is not { } servings)
            {
                total += Weigh(ingredient.Food);
                continue;
            }

            var serving = ingredient.LinkedRecipeId is { } id && linked.TryGetValue(id, out var found) ? found
                : new(Total.Nothing, $"the recipe for \"{ingredient.Name}\" was deleted");
            if (serving.Problem is not null)
            {
                return serving;
            }

            total += serving.Total * servings;
        }

        return new(total, null);
    }

    /// <summary>The weight is only empty for a food without any macros, like salt.</summary>
    private static Total Weigh(IngredientFood? chosen)
    {
        var grams = chosen?.Grams ?? 0;
        return chosen?.Label is { } label ? new Total(label.Calories, label.Protein, label.Carbs, label.Fat) * (grams / label.Grams)
            : chosen?.Id is { } id && FoodSearch.Get(id) is { } food ? new Total(food.Calories, food.Protein, food.Carbs, food.Fat) * (grams / 100)
            : Total.Nothing;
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

    /// <summary>What something contains, or why that isn't known.</summary>
    private sealed record Contents(Total Total, string? Problem);

    /// <summary>Not rounded, so that many small amounts still add up.</summary>
    private sealed record Total(decimal Calories, decimal Protein, decimal Carbs, decimal Fat)
    {
        public static readonly Total Nothing = new(0, 0, 0, 0);

        public static Total operator +(Total a, Total b) =>
            new(a.Calories + b.Calories, a.Protein + b.Protein, a.Carbs + b.Carbs, a.Fat + b.Fat);

        public static Total operator *(Total total, decimal times) =>
            new(total.Calories * times, total.Protein * times, total.Carbs * times, total.Fat * times);
    }
}

/// <summary>What one serving contains, or why that can't be calculated. All are empty for a recipe without macros.</summary>
public sealed record CalculatedMacros(Macros? Macros, IReadOnlyList<MacrosWith> WithOptional, string? Problem);

/// <summary>What one serving contains with an optional ingredient.</summary>
public sealed record MacrosWith(string Name, Macros Macros);
