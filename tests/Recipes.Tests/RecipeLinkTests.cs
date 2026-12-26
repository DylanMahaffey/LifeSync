using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Recipes.Data;

namespace Recipes.Tests;

/// <summary>Recipes that are an ingredient of another recipe.</summary>
public class RecipeLinkTests(RecipesFactory app) : IClassFixture<RecipesFactory>
{
    private const string Address = "/api/recipes";

    private static JsonObject Recipe(string title, params string?[] linkedIds) => new()
    {
        ["title"] = title,
        ["tags"] = new JsonArray(),
        ["ingredients"] = new JsonArray(
            [.. linkedIds.Select(id => new JsonObject { ["name"] = "the other one", ["amount"] = 0.5, ["linkedRecipeId"] = id })]),
        ["steps"] = new JsonArray(),
    };

    private static async Task<JsonObject> OpenAsync(HttpClient http, Uri address) =>
        (await http.GetFromJsonAsync<JsonObject>(address, TestContext.Current.CancellationToken))!;

    /// <summary>A saved recipe, and where it was when it was added.</summary>
    private sealed record Saved(string Id, Uri Address);

    private static async Task<Saved> AddAsync(HttpClient http, string title, params string?[] linkedIds)
    {
        var response = await SendAsync(http, Recipe(title, linkedIds));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var address = response.Headers.Location!;
        return new((await OpenAsync(http, address))["id"]!.GetValue<string>(), address);
    }

    private static Task<HttpResponseMessage> SendAsync(HttpClient http, JsonObject recipe) =>
        http.PostAsJsonAsync(Address, recipe, TestContext.Current.CancellationToken);

    /// <summary>Replaces a recipe, as if it was just opened.</summary>
    private static async Task<HttpResponseMessage> EditAsync(HttpClient http, Saved saved, JsonObject recipe)
    {
        var updatedAtUtc = (await OpenAsync(http, saved.Address))["updatedAtUtc"]!.DeepClone();
        var edit = new JsonObject { ["updatedAtUtc"] = updatedAtUtc, ["recipe"] = recipe };
        return await http.PutAsJsonAsync($"{Address}/{saved.Id}", edit, TestContext.Current.CancellationToken);
    }

    private static async Task DeleteAsync(HttpClient http, Saved saved) =>
        Assert.Equal(HttpStatusCode.NoContent, (await http.DeleteAsync($"{Address}/{saved.Id}", TestContext.Current.CancellationToken)).StatusCode);

    private static async Task AssertRefusedAsync(string reason, HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var answer = await response.Content.ReadFromJsonAsync<JsonObject>(TestContext.Current.CancellationToken);
        Assert.Equal(reason, Assert.Single(Assert.Single(answer!["errors"]!.AsObject()).Value!.AsArray())!.GetValue<string>());
    }

    /// <summary>The titles and addresses in "linkedRecipes" or "usedIn".</summary>
    private static IEnumerable<(string Title, string Slug)> Links(JsonObject recipe, string name) =>
        recipe[name]!.AsArray().Select(link => (link!["title"]!.GetValue<string>(), link["slug"]!.GetValue<string>()));

    private static string? LinkedId(JsonObject recipe) => recipe["ingredients"]![0]!["linkedRecipeId"]?.GetValue<string>();

    [Fact]
    public async Task A_link_leads_to_the_recipe_also_after_it_is_renamed()
    {
        var http = app.SignedIn();
        var dough = await AddAsync(http, "Pizza dough");
        var pizza = await AddAsync(http, "Pizza", dough.Id, dough.Id);
        await AddAsync(http, "Calzone", dough.Id);

        var opened = await OpenAsync(http, pizza.Address);
        Assert.Equal(dough.Id, LinkedId(opened));
        Assert.Equal([("Pizza dough", "pizza-dough")], Links(opened, "linkedRecipes"));
        Assert.Empty(Links(opened, "usedIn"));
        Assert.Equal([("Calzone", "calzone"), ("Pizza", "pizza")], Links(await OpenAsync(http, dough.Address), "usedIn"));

        Assert.Equal(HttpStatusCode.OK, (await EditAsync(http, dough, Recipe("Sourdough"))).StatusCode);
        opened = await OpenAsync(http, pizza.Address);
        Assert.Equal([("Sourdough", "sourdough")], Links(opened, "linkedRecipes"));
        Assert.Equal("the other one", opened["ingredients"]![0]!["name"]!.GetValue<string>());
    }

    [Fact]
    public async Task A_link_can_be_added_and_removed()
    {
        var http = app.SignedIn();
        var dough = await AddAsync(http, "Dough");
        var pizza = await AddAsync(http, "Pizza", (string?)null);
        Assert.Null(LinkedId(await OpenAsync(http, pizza.Address)));

        Assert.Equal(HttpStatusCode.OK, (await EditAsync(http, pizza, Recipe("Pizza", dough.Id))).StatusCode);
        Assert.Equal(dough.Id, LinkedId(await OpenAsync(http, pizza.Address)));

        Assert.Equal(HttpStatusCode.OK, (await EditAsync(http, pizza, Recipe("Pizza", (string?)null))).StatusCode);
        Assert.Null(LinkedId(await OpenAsync(http, pizza.Address)));
        Assert.Empty(Links(await OpenAsync(http, dough.Address), "usedIn"));
    }

    [Fact]
    public async Task A_recipe_still_works_after_a_linked_one_is_deleted()
    {
        var http = app.SignedIn();
        var dough = await AddAsync(http, "Dough");
        var pizza = await AddAsync(http, "Pizza", dough.Id);
        var party = await AddAsync(http, "Party", pizza.Id);
        await DeleteAsync(http, dough);

        var opened = await OpenAsync(http, pizza.Address);
        Assert.Null(LinkedId(opened));
        Assert.Empty(Links(opened, "linkedRecipes"));
        Assert.Equal("the other one", opened["ingredients"]![0]!["name"]!.GetValue<string>());

        // The pizza still has the old link in the database, which must not get in the way of recipes that use it.
        Assert.Equal(HttpStatusCode.OK, (await EditAsync(http, party, Recipe("Big party", pizza.Id))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await EditAsync(http, pizza, Recipe("Pizza", LinkedId(opened)))).StatusCode);

        // For example, in a form that was open while the dough was deleted.
        await AssertRefusedAsync(
            "The ingredient \"the other one\" links to a recipe that you don't have. Remove its link.",
            await EditAsync(http, pizza, Recipe("Pizza", dough.Id)));
    }

    [Fact]
    public async Task Loops_are_refused()
    {
        var http = app.SignedIn();
        var flour = await AddAsync(http, "Flour mix");
        var dough = await AddAsync(http, "Dough", flour.Id);
        var pizza = await AddAsync(http, "Pizza", dough.Id);
        var party = await AddAsync(http, "Party", pizza.Id);

        await AssertRefusedAsync("A recipe can't be an ingredient of itself.", await EditAsync(http, dough, Recipe("Dough", dough.Id)));
        await AssertRefusedAsync(
            "\"Pizza\" can't be an ingredient, because it already uses this recipe.",
            await EditAsync(http, dough, Recipe("Dough", pizza.Id)));
        await AssertRefusedAsync(
            "\"Party\" can't be an ingredient, because it already uses this recipe through \"Pizza\".",
            await EditAsync(http, dough, Recipe("Dough", party.Id)));
        await AssertRefusedAsync(
            "\"Party\" can't be an ingredient, because it already uses this recipe through \"Pizza\" and \"Dough\".",
            await EditAsync(http, flour, Recipe("Flour mix", party.Id)));

        Assert.Equal(flour.Id, LinkedId(await OpenAsync(http, dough.Address))); // Nothing was changed.

        // Using the same recipe in two ways isn't a loop.
        Assert.Equal(HttpStatusCode.OK, (await EditAsync(http, party, Recipe("Party", dough.Id, pizza.Id))).StatusCode);
    }

    [Fact]
    public async Task Two_recipes_saved_at_the_same_moment_cannot_make_a_loop()
    {
        var http = app.SignedIn();
        for (var round = 1; round <= 5; round++)
        {
            var dough = await AddAsync(http, "Dough");
            var pizza = await AddAsync(http, "Pizza");
            var answers = await Task.WhenAll(
                EditAsync(http, dough, Recipe("Dough", pizza.Id)), EditAsync(http, pizza, Recipe("Pizza", dough.Id)));
            Assert.Equal([HttpStatusCode.OK, HttpStatusCode.BadRequest], answers.Select(answer => answer.StatusCode).Order());
        }
    }

    [Fact]
    public async Task Someone_elses_recipe_looks_like_one_that_does_not_exist()
    {
        var owner = app.SignedIn();
        var secret = await AddAsync(owner, "Secret sauce");
        var other = app.SignedIn();
        var pasta = await AddAsync(other, "Pasta");
        var reason = "The ingredient \"the other one\" links to a recipe that you don't have. Remove its link.";
        foreach (var id in new[] { secret.Id, Guid.CreateVersion7().ToString() })
        {
            await AssertRefusedAsync(reason, await SendAsync(other, Recipe("Pasta with sauce", id)));
            await AssertRefusedAsync(reason, await EditAsync(other, pasta, Recipe("Pasta", id)));
        }

        Assert.Empty(Links(await OpenAsync(owner, secret.Address), "usedIn"));
    }

    [Fact]
    public async Task A_link_to_someone_elses_recipe_is_never_shown()
    {
        var owner = app.SignedIn();
        var secret = await AddAsync(owner, "Secret sauce");
        var other = app.SignedIn();
        var sauce = await AddAsync(other, "Sauce");
        var pasta = await AddAsync(other, "Pasta", sauce.Id);

        // Saving refuses this, so change the database.
        await using (var scope = app.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<RecipesDbContext>().Database.ExecuteSqlAsync(
                $$"""
                UPDATE "Recipes" SET "Ingredients" = jsonb_set("Ingredients", '{0,LinkedRecipeId}', to_jsonb({{secret.Id}}::text))
                WHERE "Id" = {{Guid.Parse(pasta.Id)}}
                """, TestContext.Current.CancellationToken);
        }

        var opened = await OpenAsync(other, pasta.Address);
        Assert.Null(LinkedId(opened));
        Assert.Empty(Links(opened, "linkedRecipes"));
        Assert.Empty(Links(await OpenAsync(owner, secret.Address), "usedIn"));
    }
}
