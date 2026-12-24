using System.Security.Claims;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Recipes.Data;

namespace Recipes;

/// <summary>Adds, reads, edits and deletes recipes. People only ever reach their own.</summary>
public static class RecipeEndpoints
{
    private const int LargestRequest = 1024 * 1024;

    public static void MapRecipes(this IEndpointRouteBuilder app)
    {
        var recipes = app.MapGroup("/api/recipes").RequireAuthorization();
        recipes.MapGet("/", ListAsync);
        recipes.MapGet("/{id:guid}", GetAsync);
        // These only accept JSON, which other sites can't send with someone's cookie.
        recipes.MapPost("/", AddAsync).WithMetadata(new RequestSizeLimitAttribute(LargestRequest));
        recipes.MapPut("/{id:guid}", EditAsync).WithMetadata(new RequestSizeLimitAttribute(LargestRequest));

        // Browsers don't let other sites send a DELETE.
        recipes.MapDelete("/{id:guid}", DeleteAsync);
    }

    private static async Task<Ok<List<RecipeSummary>>> ListAsync(
        ClaimsPrincipal user, RecipesDbContext db, CancellationToken cancellationToken)
    {
        return TypedResults.Ok(await Own(db.Recipes, user)
            .OrderByDescending(recipe => recipe.CreatedAtUtc)
            .Select(recipe => new RecipeSummary(recipe.Id, recipe.Title, recipe.Taste, recipe.Method, recipe.Cuisine))
            .ToListAsync(cancellationToken));
    }

    // Someone else's recipe looks the same as one that doesn't exist.
    private static async Task<Results<Ok<RecipeDetails>, NotFound>> GetAsync(
        Guid id, ClaimsPrincipal user, RecipesDbContext db, CancellationToken cancellationToken)
    {
        var recipe = await Own(db.Recipes, user).AsNoTracking()
            .SingleOrDefaultAsync(recipe => recipe.Id == id, cancellationToken);
        return recipe is null
            ? TypedResults.NotFound()
            : TypedResults.Ok(new RecipeDetails(recipe.Id, recipe.Title, recipe.Description, recipe.Taste, recipe.Method,
                recipe.Cuisine, recipe.Servings, recipe.Ingredients, recipe.Steps,
                recipe.UpdatedAtUtc));
    }

    private static async Task<Created<AddedRecipe>> AddAsync(
        RecipeInput input, ClaimsPrincipal user, RecipesDbContext db, CancellationToken cancellationToken)
    {
        var recipe = new Recipe { OwnerId = OwnerId(user) };
        input.CopyTo(recipe);
        db.Add(recipe);
        await db.SaveChangesAsync(cancellationToken);
        return TypedResults.Created($"/api/recipes/{recipe.Id}", new AddedRecipe(recipe.Id));
    }

    // A conflict means that the recipe was changed or deleted somewhere else after this person opened it.
    private static async Task<Results<NoContent, NotFound, Conflict>> EditAsync(
        Guid id, RecipeEdit edit, ClaimsPrincipal user, RecipesDbContext db, CancellationToken cancellationToken)
    {
        var recipe = await Own(db.Recipes, user).SingleOrDefaultAsync(recipe => recipe.Id == id, cancellationToken);
        if (recipe is null)
        {
            return TypedResults.NotFound();
        }

        db.Entry(recipe).Property(r => r.UpdatedAtUtc).OriginalValue = edit.UpdatedAtUtc!.Value.UtcDateTime;
        edit.Recipe!.CopyTo(recipe);
        recipe.UpdatedAtUtc = DateTime.UtcNow;
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return TypedResults.NoContent();
        }
        catch (DbUpdateConcurrencyException)
        {
            return TypedResults.Conflict();
        }
    }

    private static async Task<Results<NoContent, NotFound>> DeleteAsync(
        Guid id, ClaimsPrincipal user, RecipesDbContext db, CancellationToken cancellationToken)
    {
        var deleted = await Own(db.Recipes, user).Where(recipe => recipe.Id == id).ExecuteDeleteAsync(cancellationToken);
        return deleted == 0 ? TypedResults.NotFound() : TypedResults.NoContent();
    }

    private static IQueryable<Recipe> Own(IQueryable<Recipe> recipes, ClaimsPrincipal user)
    {
        var ownerId = OwnerId(user);
        return recipes.Where(recipe => recipe.OwnerId == ownerId);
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
    IReadOnlyList<string> Steps,
    DateTime UpdatedAtUtc);

public sealed record AddedRecipe(Guid Id);
