using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Recipes.Data;

namespace Recipes.Tests;

public class SlugTests
{
    [Theory]
    [InlineData("Tomato soup", "tomato-soup")]
    [InlineData("  Mom's \"best\" Crème Brûlée!  ", "moms-best-creme-brulee")]
    [InlineData("Mac & cheese / 2", "mac-cheese-2")]
    [InlineData("Phở bò", "pho-bo")]
    [InlineData("麻婆豆腐", "麻婆豆腐")]
    [InlineData("たまごごはん", "たまごごはん")]
    [InlineData("Чай с мёдом", "чай-с-мёдом")]
    [InlineData("टमाटर सूप", "टमाटर-सूप")]
    [InlineData("ต้มยำกุ้ง", "ต้มยำกุ้ง")]
    [InlineData("../../api?x=<b>", "api-x-b")]
    [InlineData("!!! 🍕", "recipe")]
    public void Titles_become_readable_addresses(string title, string slug) => Assert.Equal(slug, RecipeAddresses.MakeSlug(title));

    [Fact]
    public void Long_titles_are_cut_between_words()
    {
        var slug = RecipeAddresses.MakeSlug(string.Join(' ', Enumerable.Repeat("pancake", 25)));
        Assert.Equal(string.Join('-', Enumerable.Repeat("pancake", 10)), slug);
        Assert.Equal(80, RecipeAddresses.MakeSlug(new string('a', 200)).Length);
    }

    [Fact]
    public async Task Recipes_from_before_there_were_addresses_get_one()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var app = new RecipesFactory();
        await using var db = new RecipesDbContext(new DbContextOptionsBuilder<RecipesDbContext>()
            .UseNpgsql(app.ConnectionString).Options);
        await db.GetService<IMigrator>().MigrateAsync("Initial", cancellationToken);

        string[] titles = ["Soup", "Soup 2", "soup!", "Mom's Crème Brûlée", "टमाटर सूप", "ต้มยำกุ้ง", "???",
            string.Join(' ', Enumerable.Repeat("pancake", 25))];
        var owner = Guid.CreateVersion7();
        foreach (var (index, title) in titles.Index())
        {
            var created = DateTime.Parse("2026-01-01T00:00:00Z", CultureInfo.InvariantCulture).ToUniversalTime().AddDays(index);
            await db.Database.ExecuteSqlAsync($"""
                INSERT INTO "Recipes" ("Id", "OwnerId", "Title", "Taste", "Method", "Steps", "CreatedAtUtc", "UpdatedAtUtc")
                VALUES ({Guid.CreateVersion7()}, {owner}, {title}, 'Sweet', 'Baking', ARRAY[]::text[], {created}, {created})
                """, cancellationToken);
        }

        app.StartServer();
        var slugs = await db.Database.SqlQuery<string>($"""
            SELECT a."Slug" AS "Value" FROM "Addresses" a
            JOIN "Recipes" r ON r."Id" = a."RecipeId" AND r."Slug" = a."Slug" ORDER BY r."CreatedAtUtc"
            """).ToListAsync(cancellationToken);
        Assert.Equal(["soup", "soup-2", "soup-3", .. titles[3..].Select(RecipeAddresses.MakeSlug)], slugs);
    }
}
