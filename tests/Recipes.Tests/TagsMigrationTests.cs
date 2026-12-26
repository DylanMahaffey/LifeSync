using LoginServer.Tests;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Recipes.Data;

namespace Recipes.Tests;

/// <summary>Recipes used to have a taste, a method and a cuisine. The migration makes tags of them.</summary>
public sealed class TagsMigrationTests : IAsyncLifetime
{
    private const string Before = "ReadableAddresses";

    private readonly RecipesDbContext _db = new(
        new DbContextOptionsBuilder<RecipesDbContext>().UseNpgsql(TestDatabase.NewConnectionString()).Options);

    public async ValueTask InitializeAsync() => await MigrateAsync(Before);

    public ValueTask DisposeAsync() => _db.DisposeAsync();

    /// <summary>Goes to the newest migration if none is given, because recipes can only be read with that one.</summary>
    private Task MigrateAsync(string? migration = null) =>
        _db.GetService<IMigrator>().MigrateAsync(migration, TestContext.Current.CancellationToken);

    private Task<int> AddAsync(string title, string taste, string method, string? cuisine) => _db.Database.ExecuteSqlAsync(
        $"""
        INSERT INTO "Recipes" ("Id", "OwnerId", "Title", "Slug", "Taste", "Method", "Cuisine", "Steps", "Ingredients", "CreatedAtUtc", "UpdatedAtUtc")
        VALUES ({Guid.CreateVersion7()}, {Guid.CreateVersion7()}, {title}, '', {taste}, {method}, {cuisine}, ARRAY['Stir.'], '[]', now(), now())
        """, TestContext.Current.CancellationToken);

    [Theory]
    [InlineData("Sweet", "Baking", null, "Sweet, Baking")]
    [InlineData("Savory", "Cooking", "Italian", "Savory, Cooking, Italian")]
    [InlineData("Both", "Both", "MiddleEastern", "Sweet, Savory, Cooking, Baking, Middle Eastern")]
    [InlineData("Savory", "Cooking", "EasternEuropean", "Savory, Cooking, Eastern European")]
    [InlineData("Savory", "Cooking", "LatinAmerican", "Savory, Cooking, Latin American")]
    public async Task Earlier_choices_become_tags_and_can_be_restored(string taste, string method, string? cuisine, string tags)
    {
        await AddAsync("Pizza", taste, method, cuisine);

        await MigrateAsync();
        var recipe = await _db.Recipes.SingleAsync(TestContext.Current.CancellationToken);
        Assert.Equal(tags, string.Join(", ", recipe.Tags));
        Assert.Equal(("Pizza", "Stir."), (recipe.Title, Assert.Single(recipe.Steps)));

        await MigrateAsync(Before);
        var restored = await _db.Database
            .SqlQuery<string>($"""SELECT concat_ws(',', "Taste", "Method", "Cuisine") AS "Value" FROM "Recipes" """)
            .SingleAsync(TestContext.Current.CancellationToken);
        Assert.Equal(string.Join(',', new[] { taste, method, cuisine }.OfType<string>()), restored);
    }

    [Fact]
    public async Task The_cuisine_other_becomes_no_tag()
    {
        await AddAsync("Pizza", "Savory", "Baking", "Other");
        await MigrateAsync();
        Assert.Equal(["Savory", "Baking"], (await _db.Recipes.SingleAsync(TestContext.Current.CancellationToken)).Tags);
    }
}
