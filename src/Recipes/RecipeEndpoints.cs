using System.Security.Claims;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Recipes.Data;

namespace Recipes;

/// <summary>Adds and reads recipes. People only ever reach their own.</summary>
public static class RecipeEndpoints
{
    private const int LargestRequest = 1024 * 1024;

    public static void MapRecipes(this IEndpointRouteBuilder app)
    {
        var recipes = app.MapGroup("/api/recipes").RequireAuthorization();
        recipes.MapGet("/", ListAsync);
        recipes.MapGet("/{id:guid}", GetAsync);
        // Only accepts JSON, which other sites can't send with someone's cookie.
        recipes.MapPost("/", AddAsync).WithMetadata(new RequestSizeLimitAttribute(LargestRequest));
    }

    private static async Task<Ok<List<RecipeSummary>>> ListAsync(
        ClaimsPrincipal user, RecipesDbContext db, CancellationToken cancellationToken)
    {
        var ownerId = OwnerId(user);
        return TypedResults.Ok(await db.Recipes
            .Where(recipe => recipe.OwnerId == ownerId)
            .OrderByDescending(recipe => recipe.CreatedAtUtc)
            .Select(recipe => new RecipeSummary(recipe.Id, recipe.Title, recipe.Taste, recipe.Method, recipe.Cuisine))
            .ToListAsync(cancellationToken));
    }

    // Someone else's recipe looks the same as one that doesn't exist.
    private static async Task<Results<Ok<RecipeDetails>, NotFound>> GetAsync(
        Guid id, ClaimsPrincipal user, RecipesDbContext db, CancellationToken cancellationToken)
    {
        var ownerId = OwnerId(user);
        var recipe = await db.Recipes.AsNoTracking()
            .SingleOrDefaultAsync(recipe => recipe.Id == id && recipe.OwnerId == ownerId, cancellationToken);
        return recipe is null
            ? TypedResults.NotFound()
            : TypedResults.Ok(new RecipeDetails(recipe.Id, recipe.Title, recipe.Description, recipe.Taste, recipe.Method,
                recipe.Cuisine, recipe.Servings, recipe.Ingredients, recipe.Steps));
    }

    private static async Task<Created<AddedRecipe>> AddAsync(
        RecipeInput input, ClaimsPrincipal user, RecipesDbContext db, CancellationToken cancellationToken)
    {
        var recipe = input.ToRecipe(OwnerId(user));
        db.Add(recipe);
        await db.SaveChangesAsync(cancellationToken);
        return TypedResults.Created($"/api/recipes/{recipe.Id}", new AddedRecipe(recipe.Id));
    }

    private static Guid OwnerId(ClaimsPrincipal user) => Guid.Parse(user.FindFirstValue("sub")!);
}

public sealed record RecipeSummary(Guid Id, string Title, Taste Taste, Method Method, Cuisine? Cuisine);

public sealed record RecipeDetails(
    Guid Id,
    string Title,
    string? Description,
    Taste Taste,
    Method Method,
    Cuisine? Cuisine,
    int? Servings,
    IReadOnlyList<Ingredient> Ingredients,
    IReadOnlyList<string> Steps);

public sealed record AddedRecipe(Guid Id);
