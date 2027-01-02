using System.Security.Claims;
using LifeSync;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Recipes.Data;
using Recipes.Foods;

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

        app.MapGet("/api/ingredients", ListIngredientsAsync).RequireAuthorization();
    }

    // Someone else's recipes look the same as a person who doesn't exist.
    private static async Task<Results<Ok<List<RecipeSummary>>, NotFound>> ListAsync(
        string username, ClaimsPrincipal user, RecipesDbContext db, CancellationToken cancellationToken)
    {
        if (await FindSelfAsync(username, user, db, cancellationToken) is not { } person)
        {
            return TypedResults.NotFound();
        }

        var withMacros = db.Recipes.WithMacros();
        return TypedResults.Ok(await Own(db.Recipes, user)
            .OrderByDescending(recipe => recipe.CreatedAtUtc)
            .Select(recipe => new RecipeSummary(
                recipe.Id, person.Username, recipe.Slug, recipe.Title, recipe.Tags,
                recipe.Ingredients.Select(ingredient => ingredient.Name).ToList(), recipe.Servings,
                withMacros.Any(other => other.Id == recipe.Id)))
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
        if (recipe is null)
        {
            return TypedResults.NotFound();
        }

        var linkedRecipes = await db.CheckLinksAsync(recipe, cancellationToken);
        var usedIn = await db.ListUsesAsync(recipe, cancellationToken);
        var macros = await db.CalculateMacrosAsync(recipe, cancellationToken);
        return TypedResults.Ok(new RecipeDetails(recipe.Id, person.Username, recipe.Slug, recipe.Title, recipe.Description,
            recipe.Tags, recipe.Servings, macros.Macros, macros.WithOptional, macros.Problem,
            recipe.Ingredients, FindFoods(recipe.Ingredients), linkedRecipes, usedIn, recipe.Steps, recipe.UpdatedAtUtc));
    }

    /// <summary>
    /// What the person last calculated each of their ingredients with, so that they don't have to look it up again. The same
    /// ingredient is there once for each unit, because that decides what one of it weighs.
    /// </summary>
    private static async Task<Ok<UsedIngredients>> ListIngredientsAsync(
        ClaimsPrincipal user, RecipesDbContext db, CancellationToken cancellationToken)
    {
        var recipes = await Own(db.Recipes, user).AsNoTracking()
            .OrderByDescending(recipe => recipe.UpdatedAtUtc)
            .Select(recipe => recipe.Ingredients)
            .ToListAsync(cancellationToken);
        var ingredients = recipes.SelectMany(ingredients => ingredients)
            .Where(ingredient => ingredient.Food is { Servings: null })
            .DistinctBy(ingredient => (Slugs.Simplify(ingredient.Name), ingredient.Unit, HasAmount: ingredient.Amount is not null))
            .ToList();
        return TypedResults.Ok(new UsedIngredients(ingredients, FindFoods(ingredients)));
    }

    /// <summary>The foods that these ingredients are, once each.</summary>
    private static List<Food> FindFoods(IEnumerable<Ingredient> ingredients) =>
        [.. ingredients.Select(ingredient => ingredient.Food?.Id).OfType<int>().Distinct().Select(FoodSearch.Get).OfType<Food>()];

    /// <summary>
    /// Adds a recipe. When it is already there, the answer got lost and they tried again, so it is replaced with what they
    /// sent now. A conflict means that it was changed at the same moment, or that the ID is someone else's.
    /// </summary>
    private static async Task<Results<Created<SavedRecipe>, Conflict, ValidationProblem>> AddAsync(
        NewRecipe input, ClaimsPrincipal user, RecipesDbContext db, CancellationToken cancellationToken)
    {
        var (id, ownerId) = (input.Id!.Value, user.GetId());
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.LockPersonAsync(ownerId, cancellationToken); // So that it isn't added twice at once.
        var recipe = await db.Recipes.SingleOrDefaultAsync(recipe => recipe.Id == id, cancellationToken);
        if (recipe is null)
        {
            recipe = new() { Id = id, OwnerId = ownerId, Title = input.Recipe!.Title! };
            db.Add(recipe);
        }
        else if (recipe.OwnerId != ownerId)
        {
            return TypedResults.Conflict();
        }

        try
        {
            if (await SaveAsync(recipe, input.Recipe!, db, cancellationToken) is { } problem)
            {
                return RefuseIngredients(problem);
            }

            await transaction.CommitAsync(cancellationToken);
            var username = Username(user);
            return TypedResults.Created(
                $"/api/recipes/{username}/{Uri.EscapeDataString(recipe.Slug)}", new SavedRecipe(username, recipe.Slug));
        }
        catch (DbUpdateException failure) when (failure is DbUpdateConcurrencyException
            || failure.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return TypedResults.Conflict();
        }
    }

    // A conflict means that the recipe was changed or deleted somewhere else after this person opened it.
    private static async Task<Results<Ok<SavedRecipe>, NotFound, Conflict, ValidationProblem>> EditAsync(
        Guid id, RecipeEdit edit, ClaimsPrincipal user, RecipesDbContext db, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.LockPersonAsync(user.GetId(), cancellationToken); // So that deleting it meanwhile leaves its last title in the meals.
        var recipe = await Own(db.Recipes, user).SingleOrDefaultAsync(recipe => recipe.Id == id, cancellationToken);
        if (recipe is null)
        {
            return TypedResults.NotFound();
        }

        db.Entry(recipe).Property(r => r.UpdatedAtUtc).OriginalValue = edit.UpdatedAtUtc!.Value.UtcDateTime;
        try
        {
            if (await SaveAsync(recipe, edit.Recipe!, db, cancellationToken) is { } problem)
            {
                return RefuseIngredients(problem);
            }

            await transaction.CommitAsync(cancellationToken);
            return TypedResults.Ok(new SavedRecipe(Username(user), recipe.Slug));
        }
        catch (DbUpdateConcurrencyException)
        {
            return TypedResults.Conflict();
        }
    }

    /// <summary>
    /// Replaces what is in the recipe, and gives it an address if it is new or has another title now. Returns why it can't be
    /// saved with its links, or null when it was. Needs a transaction.
    /// </summary>
    private static async Task<string?> SaveAsync(
        Recipe recipe, RecipeInput input, RecipesDbContext db, CancellationToken cancellationToken)
    {
        var keepsAddress = recipe.Slug != "" && RecipeAddresses.MakeSlug(recipe.Title) == RecipeAddresses.MakeSlug(input.Title!);
        input.CopyTo(recipe);
        recipe.UpdatedAtUtc = DateTime.UtcNow;
        if (await db.FindLinkProblemAsync(recipe, cancellationToken) is { } problem)
        {
            return problem;
        }

        if (keepsAddress)
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        else
        {
            await db.SaveWithNewAddressAsync(recipe, cancellationToken);
        }

        return null;
    }

    /// <summary>Says why in the same way as the rules in <see cref="RecipeInput"/>.</summary>
    private static ValidationProblem RefuseIngredients(string reason) =>
        TypedResults.ValidationProblem(new Dictionary<string, string[]> { [nameof(RecipeInput.Ingredients)] = [reason] });

    // Recipes that use this one keep the link, which CheckLinksAsync ignores from then on. Meals keep its last title.
    private static async Task<Results<NoContent, NotFound>> DeleteAsync(
        Guid id, ClaimsPrincipal user, RecipesDbContext db, CancellationToken cancellationToken)
    {
        var ownerId = user.GetId();
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.LockPersonAsync(ownerId, cancellationToken); // So that no meal gets this recipe meanwhile.
        await db.Meals.Where(meal => meal.OwnerId == ownerId && meal.RecipeId == id).ExecuteUpdateAsync(
            meal => meal.SetProperty(m => m.Name, _ => db.Recipes.Single(recipe => recipe.Id == id).Title), cancellationToken);
        var deleted = await Own(db.Recipes, user).Where(recipe => recipe.Id == id).ExecuteDeleteAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return deleted == 0 ? TypedResults.NotFound() : TypedResults.NoContent();
    }

    /// <summary>The person with this username, if that is who is asking.</summary>
    private static async Task<Person?> FindSelfAsync(
        string username, ClaimsPrincipal user, RecipesDbContext db, CancellationToken cancellationToken)
    {
        var (ownerId, normalized) = (user.GetId(), username.ToLowerInvariant());
        return await db.People.AsNoTracking()
            .SingleOrDefaultAsync(person => person.Username == normalized && person.Id == ownerId, cancellationToken);
    }

    private static IQueryable<Recipe> Own(IQueryable<Recipe> recipes, ClaimsPrincipal user)
    {
        var ownerId = user.GetId();
        return recipes.Where(recipe => recipe.OwnerId == ownerId);
    }

    internal static string Username(ClaimsPrincipal user) => user.FindFirstValue("preferred_username")!;
}

/// <summary>
/// What the list shows, the ingredients' names so that it can be searched by them, and what the form needs to link to it.
/// </summary>
public sealed record RecipeSummary(
    Guid Id,
    string Username,
    string Slug,
    string Title,
    IReadOnlyList<string> Tags,
    IReadOnlyList<string> IngredientNames,
    int? Servings,
    bool HasMacros);

public sealed record RecipeDetails(
    Guid Id,
    string Username,
    string Slug,
    string Title,
    string? Description,
    IReadOnlyList<string> Tags,
    int? Servings,
    Macros? Macros,
    IReadOnlyList<MacrosWith> MacrosWithOptional,
    string? MacrosProblem,
    IReadOnlyList<Ingredient> Ingredients,
    IReadOnlyList<Food> Foods,
    IReadOnlyList<RecipeLink> LinkedRecipes,
    IReadOnlyList<RecipeLink> UsedIn,
    IReadOnlyList<string> Steps,
    DateTime UpdatedAtUtc);

public sealed record UsedIngredients(IReadOnlyList<Ingredient> Ingredients, IReadOnlyList<Food> Foods);

/// <summary>Where a recipe is after it was saved.</summary>
public sealed record SavedRecipe(string Username, string Slug);
