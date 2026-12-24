using Microsoft.EntityFrameworkCore;

namespace Recipes.Data;

public class RecipesDbContext(DbContextOptions<RecipesDbContext> options) : DbContext(options)
{
    public DbSet<Recipe> Recipes => Set<Recipe>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.Entity<Recipe>(recipe =>
        {
            recipe.HasIndex(r => new { r.OwnerId, r.CreatedAtUtc });
            recipe.Property(r => r.Title).HasMaxLength(RecipeInput.TitleLength);
            recipe.Property(r => r.Description).HasMaxLength(RecipeInput.DescriptionLength);
            recipe.Property(r => r.Taste).HasConversion<string>().HasMaxLength(20);
            recipe.Property(r => r.Method).HasConversion<string>().HasMaxLength(20);
            recipe.Property(r => r.Cuisine).HasConversion<string>().HasMaxLength(20);

            // Refuses an edit of a version that someone has changed since.
            recipe.Property(r => r.UpdatedAtUtc).IsConcurrencyToken();

            // A recipe is always read and saved as a whole, so its ingredients are kept with it, in order.
            recipe.OwnsMany(r => r.Ingredients, ingredient =>
            {
                ingredient.ToJson();
                ingredient.Property(i => i.Unit).HasConversion<string>();
            });
        });
}
