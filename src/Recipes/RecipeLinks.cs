using Microsoft.EntityFrameworkCore;
using Recipes.Data;

namespace Recipes;

/// <summary>Follows the links between a person's recipes, which are made by using one as an ingredient of another.</summary>
public static class RecipeLinks
{
    /// <summary>
    /// Why a recipe can't be saved with its links, or null when it can. Someone else's recipe gets the same answer as one
    /// that doesn't exist. Needs a transaction, which has to last until the recipe is saved.
    /// </summary>
    public static async Task<string?> FindLinkProblemAsync(
        this RecipesDbContext db, Recipe recipe, CancellationToken cancellationToken)
    {
        var linked = recipe.Ingredients.Where(ingredient => ingredient.LinkedRecipeId is not null).ToList();
        if (linked.Count == 0)
        {
            return null;
        }

        // One at a time for each person, because two recipes that are saved at the same moment could make a loop together.
        await db.Database.ExecuteSqlAsync(
            $"""SELECT 1 FROM "People" WHERE "Id" = {recipe.OwnerId} FOR UPDATE""", cancellationToken);
        var saved = await db.Recipes.Where(other => other.OwnerId == recipe.OwnerId)
            .Select(other => new LinkedRecipe(
                other.Id, other.Title, other.Ingredients.Select(ingredient => ingredient.LinkedRecipeId).ToList()))
            .ToDictionaryAsync(other => other.Id, cancellationToken);

        if (linked.Any(ingredient => ingredient.LinkedRecipeId == recipe.Id))
        {
            return "A recipe can't be an ingredient of itself.";
        }

        if (linked.Find(ingredient => !saved.ContainsKey(ingredient.LinkedRecipeId!.Value)) is { } unknown)
        {
            return $"The ingredient \"{unknown.Name}\" links to a recipe that you don't have. Remove its link.";
        }

        return FindLoop(recipe.Id, linked.Select(ingredient => saved[ingredient.LinkedRecipeId!.Value]), saved) is [var first, .. var others]
            ? $"\"{first}\" can't be an ingredient, because it already uses this recipe{Through(others)}."
            : null;
    }

    private static string Through(List<string> titles) =>
        titles.Count == 0 ? "" : $" through {string.Join(" and ", titles.Select(title => $"\"{title}\""))}";

    /// <summary>
    /// The titles on the shortest way from one of the linked recipes to the recipe that is being saved. Empty when there is
    /// none. Doesn't call itself, because a very long chain of recipes would crash the server.
    /// </summary>
    private static List<string> FindLoop(Guid recipeId, IEnumerable<LinkedRecipe> linked, Dictionary<Guid, LinkedRecipe> saved)
    {
        var usedBy = new Dictionary<LinkedRecipe, LinkedRecipe?>();
        var next = new Queue<LinkedRecipe>();
        Follow(linked, null);
        while (next.TryDequeue(out var recipe))
        {
            if (recipe.Links.Contains(recipeId))
            {
                var titles = new List<string>();
                for (var step = recipe; step is not null; step = usedBy[step])
                {
                    titles.Insert(0, step.Title);
                }

                return titles;
            }

            // A recipe that was deleted isn't there anymore, but the links to it are.
            Follow(recipe.Links.OfType<Guid>().Select(id => saved.GetValueOrDefault(id)).OfType<LinkedRecipe>(), recipe);
        }

        return [];

        void Follow(IEnumerable<LinkedRecipe> recipes, LinkedRecipe? from)
        {
            foreach (var recipe in recipes.Where(recipe => usedBy.TryAdd(recipe, from)))
            {
                next.Enqueue(recipe);
            }
        }
    }

    /// <summary>The recipes that the ingredients link to. Takes away links to any that the person doesn't have (anymore).</summary>
    public static async Task<List<RecipeLink>> CheckLinksAsync(
        this RecipesDbContext db, Recipe recipe, CancellationToken cancellationToken)
    {
        var ids = recipe.Ingredients.Select(ingredient => ingredient.LinkedRecipeId).OfType<Guid>().Distinct().ToList();
        if (ids.Count == 0)
        {
            return [];
        }

        var links = await db.ToLinks(db.Recipes.Where(other => other.OwnerId == recipe.OwnerId && ids.Contains(other.Id)))
            .ToListAsync(cancellationToken);
        foreach (var ingredient in recipe.Ingredients.Where(ingredient => !links.Exists(link => link.Id == ingredient.LinkedRecipeId)))
        {
            ingredient.LinkedRecipeId = null;
        }

        return links;
    }

    /// <summary>The person's recipes that have this one as an ingredient.</summary>
    public static Task<List<RecipeLink>> ListUsesAsync(
        this RecipesDbContext db, Recipe recipe, CancellationToken cancellationToken) =>
        db.ToLinks(db.Recipes
            .Where(other => other.OwnerId == recipe.OwnerId
                && other.Ingredients.Any(ingredient => ingredient.LinkedRecipeId == recipe.Id))
            .OrderBy(other => other.Title))
            .ToListAsync(cancellationToken);

    /// <summary>The recipes with macros, typed in or calculated.</summary>
    public static IQueryable<Recipe> WithMacros(this IQueryable<Recipe> recipes) =>
        recipes.Where(recipe => recipe.Macros != null || recipe.Ingredients.Any(ingredient => ingredient.Food != null));

    private static IQueryable<RecipeLink> ToLinks(this RecipesDbContext db, IQueryable<Recipe> recipes)
    {
        var withMacros = db.Recipes.WithMacros();
        return recipes.Select(recipe => new RecipeLink(recipe.Id, recipe.Slug, recipe.Title, recipe.Servings,
            withMacros.Any(other => other.Id == recipe.Id)));
    }

    /// <summary>The macros of a recipe. Only reads the person's other recipes if it needs servings of one.</summary>
    public static async Task<CalculatedMacros> CalculateMacrosAsync(
        this RecipesDbContext db, Recipe recipe, CancellationToken cancellationToken)
    {
        var own = recipe.Ingredients.Exists(ingredient => ingredient.Food?.Servings is not null)
            ? await db.Recipes.AsNoTracking().Where(other => other.OwnerId == recipe.OwnerId)
                .ToDictionaryAsync(other => other.Id, cancellationToken)
            : [];
        return MacroCalculator.Calculate(recipe, own);
    }

    /// <summary>What is needed to follow links.</summary>
    private sealed record LinkedRecipe(Guid Id, string Title, List<Guid?> Links);
}

/// <summary>Another recipe of the same person, and what is needed to count its macros.</summary>
public sealed record RecipeLink(Guid Id, string Slug, string Title, int? Servings, bool HasMacros);
