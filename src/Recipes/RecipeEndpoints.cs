using System.Security.Claims;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Recipes.Data;

namespace Recipes;

/// <summary>Adds, reads, edits and deletes recipes. People only ever reach their own.</summary>
public static class RecipeEndpoints
{
    private const int LargestRequest = 1024 * 1024;

    public static void MapRecipes(this IEndpointRouteBuilder app)
    {
        var recipes = app.MapGroup("/api/recipes").RequireAuthorization();
        recipes.MapGet("/{username}", ListAsync);
        recipes.MapGet("/{username}/{slug}", GetAsync);

        // These only accept JSON, which other sites can't send with someone's cookie.
        recipes.MapPost("/", AddAsync).WithMetadata(new RequestSizeLimitAttribute(LargestRequest));
        recipes.MapPut("/{id:guid}", EditAsync).WithMetadata(new RequestSizeLimitAttribute(LargestRequest));

        // Browsers don't let other sites send a DELETE.
        recipes.MapDelete("/{id:guid}", DeleteAsync);
    }

    // Someone else's recipes look the same as a person who doesn't exist.
    private static async Task<Results<Ok<List<RecipeSummary>>, NotFound>> ListAsync(
        string username, ClaimsPrincipal user, RecipesDbContext db, CancellationToken cancellationToken)
    {
        if (await FindSelfAsync(username, user, db, cancellationToken) is not { } person)
        {
            return TypedResults.NotFound();
        }

        return TypedResults.Ok(await Own(db.Recipes, user)
            .OrderByDescending(recipe => recipe.CreatedAtUtc)
            .Select(recipe => new RecipeSummary(
                recipe.Id, person.Username, recipe.Slug, recipe.Title, recipe.Taste, recipe.Method, recipe.Cuisine))
            .ToListAsync(cancellationToken));
    }

    private static async Task<Results<Ok<RecipeDetails>, NotFound>> GetAsync(
        string username, string slug, ClaimsPrincipal user, RecipesDbContext db, CancellationToken cancellationToken)
    {
        if (await FindSelfAsync(username, user, db, cancellationToken) is not { } person)
        {
            return TypedResults.NotFound();
        }

        var normalized = Slugs.Normalize(slug);
        var recipe = await db.Addresses.AsNoTracking()
            .Where(address => address.OwnerId == person.Id && address.Slug == normalized)
            .Select(address => address.Recipe)
            .SingleOrDefaultAsync(cancellationToken);
        return recipe is null
            ? TypedResults.NotFound()
            : TypedResults.Ok(new RecipeDetails(recipe.Id, person.Username, recipe.Slug, recipe.Title, recipe.Description, recipe.Taste, recipe.Method,
                recipe.Cuisine, recipe.Servings, recipe.Ingredients, recipe.Steps,
                recipe.UpdatedAtUtc));
    }

    private static async Task<Created<SavedRecipe>> AddAsync(
        RecipeInput input, ClaimsPrincipal user, RecipesDbContext db, CancellationToken cancellationToken)
    {
        var recipe = new Recipe { OwnerId = OwnerId(user) };
        input.CopyTo(recipe);
        db.Add(recipe);
        await SaveWithNewAddressAsync(recipe, db, cancellationToken);
        var username = Username(user);
        return TypedResults.Created(
            $"/api/recipes/{username}/{Uri.EscapeDataString(recipe.Slug)}", new SavedRecipe(username, recipe.Slug));
    }

    // A conflict means that the recipe was changed or deleted somewhere else after this person opened it.
    private static async Task<Results<Ok<SavedRecipe>, NotFound, Conflict>> EditAsync(
        Guid id, RecipeEdit edit, ClaimsPrincipal user, RecipesDbContext db, CancellationToken cancellationToken)
    {
        var recipe = await Own(db.Recipes, user).SingleOrDefaultAsync(recipe => recipe.Id == id, cancellationToken);
        if (recipe is null)
        {
            return TypedResults.NotFound();
        }

        db.Entry(recipe).Property(r => r.UpdatedAtUtc).OriginalValue = edit.UpdatedAtUtc!.Value.UtcDateTime;
        var oldTitle = recipe.Title;
        edit.Recipe!.CopyTo(recipe);
        recipe.UpdatedAtUtc = DateTime.UtcNow;
        try
        {
            if (Slugs.From(recipe.Title) == Slugs.From(oldTitle))
            {
                await db.SaveChangesAsync(cancellationToken);
            }
            else
            {
                await SaveWithNewAddressAsync(recipe, db, cancellationToken);
            }

            return TypedResults.Ok(new SavedRecipe(Username(user), recipe.Slug));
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

    /// <summary>
    /// Saves a recipe with an address made from its title: "soup", or "soup-2" when another of the person's recipes has
    /// or had that one.
    /// </summary>
    private static async Task SaveWithNewAddressAsync(Recipe recipe, RecipesDbContext db, CancellationToken cancellationToken)
    {
        const int mostTries = 4;
        var wanted = Slugs.From(recipe.Title);
        for (var attempt = 1; ; attempt++)
        {
            var taken = await db.Addresses
                .Where(address => address.OwnerId == recipe.OwnerId
                    && (address.Slug == wanted || address.Slug.StartsWith(wanted + "-")))
                .ToDictionaryAsync(address => address.Slug, address => address.RecipeId, cancellationToken);
            recipe.Slug = Enumerable.Range(1, taken.Count + 1)
                .Select(number => number == 1 ? wanted : $"{wanted}-{number}")
                .First(slug => !taken.TryGetValue(slug, out var recipeId) || recipeId == recipe.Id);

            var added = taken.ContainsKey(recipe.Slug)
                ? null // The recipe had this title before.
                : db.Add(new RecipeAddress { OwnerId = recipe.OwnerId, Slug = recipe.Slug, RecipeId = recipe.Id });
            try
            {
                await db.SaveChangesAsync(cancellationToken);
                return;
            }
            catch (DbUpdateException exception) when (added is not null && attempt < mostTries
                && exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
            {
                added.State = EntityState.Detached; // Another request took the address first, so choose again.
            }
        }
    }

    /// <summary>The person with this username, if that is who is asking.</summary>
    private static async Task<Person?> FindSelfAsync(
        string username, ClaimsPrincipal user, RecipesDbContext db, CancellationToken cancellationToken)
    {
        var (ownerId, normalized) = (OwnerId(user), username.ToLowerInvariant());
        return await db.People.AsNoTracking()
            .SingleOrDefaultAsync(person => person.Username == normalized && person.Id == ownerId, cancellationToken);
    }

    private static IQueryable<Recipe> Own(IQueryable<Recipe> recipes, ClaimsPrincipal user)
    {
        var ownerId = OwnerId(user);
        return recipes.Where(recipe => recipe.OwnerId == ownerId);
    }

    private static Guid OwnerId(ClaimsPrincipal user) => Guid.Parse(user.FindFirstValue("sub")!);

    private static string Username(ClaimsPrincipal user) => user.FindFirstValue("preferred_username")!;
}

public sealed record RecipeSummary(
    Guid Id, string Username, string Slug, string Title, Taste Taste, Method Method, Cuisine? Cuisine);

public sealed record RecipeDetails(
    Guid Id,
    string Username,
    string Slug,
    string Title,
    string? Description,
    Taste Taste,
    Method Method,
    Cuisine? Cuisine,
    int? Servings,
    IReadOnlyList<Ingredient> Ingredients,
    IReadOnlyList<string> Steps,
    DateTime UpdatedAtUtc);

/// <summary>Where a recipe is after it was saved.</summary>
public sealed record SavedRecipe(string Username, string Slug);
