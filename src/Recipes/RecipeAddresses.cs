using LifeSync;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Recipes.Data;

namespace Recipes;

/// <summary>Gives recipes their web addresses.</summary>
public static class RecipeAddresses
{
    /// <summary>The last part of the address that a recipe with this title gets, before any number is added.</summary>
    public static string MakeSlug(string title) => Slugs.From(title, whenEmpty: "recipe");

    /// <summary>
    /// Gives an address to the recipes that were saved before there were addresses. The migration doesn't, because its
    /// SQL would need a second copy of the rules in <see cref="Slugs"/>.
    /// </summary>
    public static async Task AddMissingAddressesAsync(this RecipesDbContext db, CancellationToken cancellationToken)
    {
        var recipes = await db.Recipes.Where(recipe => recipe.Slug == "")
            .OrderBy(recipe => recipe.CreatedAtUtc).ToListAsync(cancellationToken);
        foreach (var recipe in recipes)
        {
            await db.SaveWithNewAddressAsync(recipe, cancellationToken);
        }
    }

    /// <summary>
    /// Saves a recipe with an address made from its title: "soup", or "soup-2" when another of the person's recipes has
    /// or had that one.
    /// </summary>
    public static async Task SaveWithNewAddressAsync(
        this RecipesDbContext db, Recipe recipe, CancellationToken cancellationToken)
    {
        const int mostTries = 4;
        var wanted = MakeSlug(recipe.Title);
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
}
