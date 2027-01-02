using LifeSync;
using Microsoft.EntityFrameworkCore;

namespace Recipes.Data;

public class RecipesDbContext(DbContextOptions<RecipesDbContext> options) : DbContext(options)
{
    public DbSet<Person> People => Set<Person>();
    public DbSet<Recipe> Recipes => Set<Recipe>();
    public DbSet<RecipeAddress> Addresses => Set<RecipeAddress>();
    public DbSet<Meal> Meals => Set<Meal>();

    /// <summary>Remembers the username that the login server gave, each time someone signs in.</summary>
    public Task SavePersonAsync(Guid id, string username, CancellationToken cancellationToken) =>
        Database.ExecuteSqlAsync($"""
            INSERT INTO "People" ("Id", "Username") VALUES ({id}, {username})
            ON CONFLICT ("Id") DO UPDATE SET "Username" = EXCLUDED."Username"
            """, cancellationToken);

    /// <summary>Locks the person until the transaction ends, so that two changes to their recipes or meals wait for each other.</summary>
    public Task LockPersonAsync(Guid id, CancellationToken cancellationToken) =>
        Database.ExecuteSqlAsync($"""SELECT 1 FROM "People" WHERE "Id" = {id} FOR UPDATE""", cancellationToken);

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Person>(person =>
        {
            person.Property(p => p.Id).ValueGeneratedNever();
            person.Property(p => p.Username).HasMaxLength(30);
            person.HasIndex(p => p.Username).IsUnique();
        });

        modelBuilder.Entity<RecipeAddress>(address =>
        {
            address.HasKey(a => new { a.OwnerId, a.Slug });
            address.Property(a => a.Slug).HasMaxLength(Slugs.LongestWithNumber);
            address.HasOne(a => a.Recipe).WithMany().HasForeignKey(a => a.RecipeId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Meal>(meal =>
        {
            meal.HasIndex(m => new { m.OwnerId, m.Date });
            meal.Property(m => m.Name).HasMaxLength(RecipeInput.TitleLength);
            meal.HasOne(m => m.Recipe).WithMany().HasForeignKey(m => m.RecipeId).OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<Recipe>(recipe =>
        {
            recipe.HasIndex(r => new { r.OwnerId, r.CreatedAtUtc });
            recipe.Property(r => r.Title).HasMaxLength(RecipeInput.TitleLength);
            recipe.Property(r => r.Slug).HasMaxLength(Slugs.LongestWithNumber);
            recipe.Property(r => r.Description).HasMaxLength(RecipeInput.DescriptionLength);

            // Saved to a tenth of a gram.
            recipe.ComplexProperty(r => r.Macros, macros =>
            {
                macros.Property(m => m.Protein).HasPrecision(5, 1);
                macros.Property(m => m.Carbs).HasPrecision(5, 1);
                macros.Property(m => m.Fat).HasPrecision(5, 1);
            });

            // Refuses an edit of a version that someone has changed since.
            recipe.Property(r => r.UpdatedAtUtc).IsConcurrencyToken();

            // A recipe is always read and saved as a whole, so its ingredients are kept with it, in order.
            recipe.OwnsMany(r => r.Ingredients, ingredient =>
            {
                ingredient.ToJson();
                ingredient.Property(i => i.Unit).HasConversion<string>();
                ingredient.OwnsOne(i => i.Food, food => food.OwnsOne(f => f.Label));
            });
        });
    }
}
