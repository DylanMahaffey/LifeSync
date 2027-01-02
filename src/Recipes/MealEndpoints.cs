using System.Linq.Expressions;
using System.Security.Claims;
using LifeSync;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Recipes.Data;

namespace Recipes;

/// <summary>Reads and changes what someone plans to eat this week and next week. People only ever reach their own meals.</summary>
public static class MealEndpoints
{
    private const int DaysShown = 14;
    private const int LargestRequest = 16 * 1024;

    public static void MapMeals(this IEndpointRouteBuilder app)
    {
        var meals = app.MapGroup("/api/meals").RequireAuthorization();
        meals.MapGet("/", ListAsync);
        meals.MapGet("/{id:guid}", GetAsync);

        // Other sites can't send any of these with someone's cookie: two only accept JSON, the other is a DELETE.
        meals.MapPost("/", AddAsync).WithMetadata(new RequestSizeLimitAttribute(LargestRequest));
        meals.MapPut("/{id:guid}", EditAsync).WithMetadata(new RequestSizeLimitAttribute(LargestRequest));
        meals.MapDelete("/{id:guid}", DeleteAsync);
    }

    /// <summary>
    /// The two weeks that start on a date. Meals with a time come first on each day, then the others in the order in which
    /// they were added.
    /// </summary>
    private static async Task<Ok<List<MealDetails>>> ListAsync(
        [UpToAYearAhead] DateOnly from, ClaimsPrincipal user, RecipesDbContext db, CancellationToken cancellationToken)
    {
        var end = from.AddDays(DaysShown);
        return TypedResults.Ok(await Own(db, user).Where(meal => meal.Date >= from && meal.Date < end)
            .OrderBy(meal => meal.Date).ThenBy(meal => meal.Time == null).ThenBy(meal => meal.Time).ThenBy(meal => meal.Id)
            .Select(Describe(user)).ToListAsync(cancellationToken));
    }

    private static async Task<Results<Ok<MealDetails>, NotFound>> GetAsync(
        Guid id, ClaimsPrincipal user, RecipesDbContext db, CancellationToken cancellationToken) =>
        await Own(db, user).Where(meal => meal.Id == id).Select(Describe(user)).SingleOrDefaultAsync(cancellationToken) is { } meal
            ? TypedResults.Ok(meal)
            : TypedResults.NotFound();

    /// <summary>
    /// Adds a meal. When it is already there, the answer got lost and they tried again, so it is replaced with what they sent
    /// now. A conflict means that the ID is someone else's.
    /// </summary>
    private static async Task<Results<Created<SavedMeal>, Conflict, ValidationProblem>> AddAsync(
        NewMeal input, ClaimsPrincipal user, RecipesDbContext db, CancellationToken cancellationToken)
    {
        var (id, ownerId) = (input.Id!.Value, user.GetId());
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.LockPersonAsync(ownerId, cancellationToken); // So that it isn't added twice at once.
        var meal = await db.Meals.SingleOrDefaultAsync(meal => meal.Id == id, cancellationToken);
        if (meal is null)
        {
            meal = new() { Id = id, OwnerId = ownerId, Date = input.Date!.Value, Name = "" };
            db.Add(meal);
        }
        else if (meal.OwnerId != ownerId)
        {
            return TypedResults.Conflict();
        }
        else
        {
            meal.Date = input.Date!.Value;
        }

        try
        {
            if (!await SaveAsync(meal, input.Meal!, db, cancellationToken))
            {
                return RefuseRecipe();
            }
        }
        catch (DbUpdateException failure) when (failure.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return TypedResults.Conflict();
        }

        await transaction.CommitAsync(cancellationToken);
        return TypedResults.Created($"/api/meals/{id}", new SavedMeal(id));
    }

    /// <summary>The last change wins, because a meal is small and only its owner can change it.</summary>
    private static async Task<Results<Ok<SavedMeal>, NotFound, ValidationProblem>> EditAsync(
        Guid id, MealInput input, ClaimsPrincipal user, RecipesDbContext db, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.LockPersonAsync(user.GetId(), cancellationToken); // So that it isn't deleted meanwhile.
        if (await Own(db, user).SingleOrDefaultAsync(meal => meal.Id == id, cancellationToken) is not { } meal)
        {
            return TypedResults.NotFound();
        }

        if (!await SaveAsync(meal, input, db, cancellationToken))
        {
            return RefuseRecipe();
        }

        await transaction.CommitAsync(cancellationToken);
        return TypedResults.Ok(new SavedMeal(id));
    }

    private static async Task<Results<NoContent, NotFound>> DeleteAsync(
        Guid id, ClaimsPrincipal user, RecipesDbContext db, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.LockPersonAsync(user.GetId(), cancellationToken); // So that it isn't being saved meanwhile.
        var deleted = await Own(db, user).Where(meal => meal.Id == id).ExecuteDeleteAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return deleted == 0 ? TypedResults.NotFound() : TypedResults.NoContent();
    }

    /// <summary>
    /// Saves what was sent. False when the person has no such recipe. Needs a transaction, and locks the person first, so that
    /// the recipe isn't deleted in between.
    /// </summary>
    private static async Task<bool> SaveAsync(Meal meal, MealInput input, RecipesDbContext db, CancellationToken cancellationToken)
    {
        if (input.RecipeId is { } recipeId
            && !await db.Recipes.AnyAsync(recipe => recipe.Id == recipeId && recipe.OwnerId == meal.OwnerId, cancellationToken))
        {
            return false;
        }

        (meal.Name, meal.Time, meal.RecipeId) = (input.Name!.Trim(), input.Time, input.RecipeId);
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    // Someone else's recipe looks the same as one that doesn't exist.
    private static ValidationProblem RefuseRecipe() => TypedResults.ValidationProblem(new Dictionary<string, string[]>
    {
        [nameof(MealInput.RecipeId)] = ["That recipe has been deleted. Pick another one, or type what it is."],
    });

    private static IQueryable<Meal> Own(RecipesDbContext db, ClaimsPrincipal user)
    {
        var ownerId = user.GetId();
        return db.Meals.Where(meal => meal.OwnerId == ownerId);
    }

    private static Expression<Func<Meal, MealDetails>> Describe(ClaimsPrincipal user)
    {
        var username = RecipeEndpoints.Username(user);
        return meal => new MealDetails(
            meal.Id, meal.Date, meal.Time, meal.Recipe == null ? meal.Name : meal.Recipe.Title,
            meal.Recipe == null ? null : new PlannedRecipe(meal.Recipe.Id, username, meal.Recipe.Slug));
    }
}

/// <summary>The recipe is null for something that was typed in, and when the recipe has been deleted since.</summary>
public sealed record MealDetails(Guid Id, DateOnly Date, TimeOnly? Time, string Name, PlannedRecipe? Recipe);

/// <summary>What is needed to link to a recipe.</summary>
public sealed record PlannedRecipe(Guid Id, string Username, string Slug);

public sealed record SavedMeal(Guid Id);
