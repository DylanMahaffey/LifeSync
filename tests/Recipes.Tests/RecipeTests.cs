using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Recipes.Data;

namespace Recipes.Tests;

public class RecipeTests(RecipesFactory app) : IClassFixture<RecipesFactory>
{
    private const string Address = NewRecipes.Address;

    private static JsonObject Pancakes() => new()
    {
        ["title"] = "Pancakes",
        ["description"] = "For a slow morning",
        ["tags"] = new JsonArray("Sweet", "American", "Slow morning"),
        ["servings"] = 4,
        ["macros"] = Macros(),
        ["ingredients"] = new JsonArray(
            Ingredient("Flour", amount: 1.5, unit: "cup"),
            Ingredient("Eggs", amount: 2),
            Ingredient("Berries", amountText: "a handful", optional: true),
            Ingredient("Salt", toTaste: true)),
        ["steps"] = new JsonArray("Mix everything.", "Fry."),
    };

    private static JsonObject Macros() => new() { ["calories"] = 320, ["protein"] = 9.5, ["carbs"] = 48, ["fat"] = 0 };

    private static JsonObject Ingredient(string name, double? amount = null, string? unit = null, string? amountText = null,
        bool toTaste = false, bool optional = false) => new()
        {
            ["amount"] = amount,
            ["unit"] = unit,
            ["amountText"] = amountText,
            ["toTaste"] = toTaste,
            ["optional"] = optional,
            ["name"] = name,
            ["food"] = null,
            ["linkedRecipeId"] = null,
        };

    /// <summary>Saves a new recipe, and returns the address to read it from.</summary>
    private static async Task<string> AddAsync(HttpClient http, JsonObject recipe)
    {
        var response = await http.SendRecipeAsync(recipe);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var saved = (await response.Content.ReadFromJsonAsync<SavedRecipe>())!;
        var address = response.Headers.Location!.OriginalString;
        Assert.Equal($"{Address}/{saved.Username}/{saved.Slug}", Uri.UnescapeDataString(address));
        return address;
    }

    private static JsonObject Titled(string title)
    {
        var recipe = Pancakes();
        recipe["title"] = title;
        return recipe;
    }

    /// <summary>A recipe as it would be sent, and what the server adds to it.</summary>
    private sealed record Opened(JsonObject Recipe, string Id, string Slug, string UpdatedAtUtc);

    private static async Task<Opened> OpenAsync(HttpClient http, string address)
    {
        var recipe = (await http.GetFromJsonAsync<JsonObject>(address))!;
        var opened = new Opened(recipe, Take("id"), Take("slug"), Take("updatedAtUtc"));
        Assert.Equal(address.Split('/')[^2], Take("username"));
        foreach (var name in new[] { "macrosWithOptional", "foods", "linkedRecipes", "usedIn" })
        {
            AssertSame(new JsonArray(), recipe[name]);
            recipe.Remove(name);
        }

        Assert.Null(recipe["macrosProblem"]);
        recipe.Remove("macrosProblem");

        return opened;

        string Take(string name)
        {
            var value = recipe[name]!.GetValue<string>();
            recipe.Remove(name);
            return value;
        }
    }

    private static Task<HttpResponseMessage> SendEditAsync(
        HttpClient http, string id, string? updatedAtUtc, JsonObject recipe) =>
        http.PutAsJsonAsync($"{Address}/{id}", new JsonObject { ["updatedAtUtc"] = updatedAtUtc, ["recipe"] = recipe });

    private static async Task<HttpStatusCode> EditAsync(HttpClient http, Opened opened, JsonObject recipe) =>
        (await SendEditAsync(http, opened.Id, opened.UpdatedAtUtc, recipe)).StatusCode;

    /// <summary>Everything in the person's own list.</summary>
    private static async Task<JsonArray> ListAsync(HttpClient http) =>
        (await http.GetFromJsonAsync<JsonArray>($"{Address}/{await UsernameAsync(http)}"))!;

    private static async Task<string> UsernameAsync(HttpClient http) =>
        (await http.GetFromJsonAsync<JsonObject>("/api/me"))!["username"]!.GetValue<string>();

    private static JsonObject Waffles() => new()
    {
        ["title"] = "Waffles",
        ["description"] = null,
        ["tags"] = new JsonArray(),
        ["servings"] = null,
        ["macros"] = null,
        ["ingredients"] = new JsonArray(Ingredient("Butter", amountText: "plenty"), Ingredient("Flour", amount: 2)),
        ["steps"] = new JsonArray("Bake."),
    };

    private static void AssertSame(JsonNode expected, JsonNode? actual) =>
        Assert.True(JsonNode.DeepEquals(expected, actual), $"Expected {expected}\nbut got {actual}");

    [Fact]
    public async Task A_recipe_comes_back_as_it_was_saved()
    {
        var http = app.SignedIn();
        var opened = await OpenAsync(http, await AddAsync(http, Pancakes()));

        AssertSame(Pancakes(), opened.Recipe);
        Assert.Equal(7, Guid.Parse(opened.Id).Version);
    }

    [Fact]
    public async Task Only_a_title_is_needed()
    {
        var http = app.SignedIn();
        var address = await AddAsync(http, new()
        {
            ["title"] = "  Toast ",
            ["description"] = " ",
            ["tags"] = new JsonArray(),
            ["ingredients"] = new JsonArray(),
            ["steps"] = new JsonArray(),
        });

        AssertSame(
            new JsonObject
            {
                ["title"] = "Toast",
                ["description"] = null,
                ["tags"] = new JsonArray(),
                ["servings"] = null,
                ["macros"] = null,
                ["ingredients"] = new JsonArray(),
                ["steps"] = new JsonArray(),
            },
            (await OpenAsync(http, address)).Recipe);
    }

    [Fact]
    public async Task Repeated_tags_are_saved_once()
    {
        var http = app.SignedIn();
        var recipe = Pancakes();
        recipe["tags"] = new JsonArray(" Italian ", "Baking", "italian");

        AssertSame(new JsonArray("Italian", "Baking"), (await OpenAsync(http, await AddAsync(http, recipe))).Recipe["tags"]);
    }

    [Fact]
    public async Task Macros_can_be_added_changed_and_removed()
    {
        var http = app.SignedIn();
        var recipe = Pancakes();
        recipe["macros"] = null;
        var address = await AddAsync(http, recipe);

        // Saved to a tenth of a gram.
        foreach (var (sent, saved) in new[] { (0.04, 0.0), (12.36, 12.4), (1000, 1000) })
        {
            AssertSame(WithProtein(saved), await EditAndOpenAsync(WithProtein(sent)));
        }

        AssertSame(recipe, await EditAndOpenAsync(recipe));

        JsonObject WithProtein(double grams)
        {
            var changed = Pancakes();
            changed["macros"]!["protein"] = grams;
            return changed;
        }

        async Task<JsonNode> EditAndOpenAsync(JsonObject changed)
        {
            var opened = await OpenAsync(http, address);
            Assert.Equal(HttpStatusCode.OK, await EditAsync(http, opened, (JsonObject)changed.DeepClone()));
            return (await OpenAsync(http, address)).Recipe;
        }
    }

    [Fact]
    public async Task Recipes_saved_before_ingredients_had_options_still_open()
    {
        var http = app.SignedIn();
        var address = await AddAsync(http, Pancakes());
        var id = Guid.Parse((await OpenAsync(http, address)).Id);
        await using (var scope = app.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<RecipesDbContext>().Database.ExecuteSqlAsync(
                $$"""
                UPDATE "Recipes" SET "Ingredients" = '[{"Amount": 1.5, "Unit": "Cup", "Name": "Flour"}]'
                WHERE "Id" = {{id}}
                """);
        }

        AssertSame(
            new JsonArray(Ingredient("Flour", amount: 1.5, unit: "cup")),
            (await OpenAsync(http, address)).Recipe["ingredients"]);
    }

    [Fact]
    public async Task The_list_shows_the_newest_recipe_first()
    {
        var http = app.SignedIn();
        var username = await UsernameAsync(http);
        AssertSame(new JsonArray(), await ListAsync(http));

        var older = await OpenAsync(http, await AddAsync(http, Pancakes()));
        var newer = await OpenAsync(http, await AddAsync(http, Waffles()));
        var water = Titled("Water");
        water["ingredients"] = new JsonArray();
        var newest = await OpenAsync(http, await AddAsync(http, water));
        AssertSame(new JsonArray(Summary(newest), Summary(newer), Summary(older)), await ListAsync(http));

        JsonObject Summary(Opened opened) => new()
        {
            ["id"] = opened.Id,
            ["username"] = username,
            ["slug"] = opened.Slug,
            ["title"] = opened.Recipe["title"]!.DeepClone(),
            ["tags"] = opened.Recipe["tags"]!.DeepClone(),
            ["ingredientNames"] = new JsonArray(
                [.. opened.Recipe["ingredients"]!.AsArray().Select(ingredient => ingredient!["name"]!.DeepClone())]),
            ["servings"] = opened.Recipe["servings"]?.DeepClone(),
            ["hasMacros"] = opened.Recipe["macros"] is not null,
        };
    }

    [Fact]
    public async Task Editing_replaces_everything_in_a_recipe()
    {
        var http = app.SignedIn();
        var address = await AddAsync(http, Pancakes());
        var first = await OpenAsync(http, address);

        Assert.Equal(HttpStatusCode.OK, await EditAsync(http, first, Waffles()));
        var second = await OpenAsync(http, address);
        AssertSame(Waffles(), second.Recipe);
        Assert.Equal(first.Id, second.Id);
        Assert.NotEqual(first.UpdatedAtUtc, second.UpdatedAtUtc);

        Assert.Equal(HttpStatusCode.OK, await EditAsync(http, second, Pancakes()));
        AssertSame(Pancakes(), (await OpenAsync(http, address)).Recipe);
    }

    [Fact]
    public async Task An_older_version_cannot_replace_a_newer_one()
    {
        var http = app.SignedIn();
        var address = await AddAsync(http, Pancakes());
        var opened = await OpenAsync(http, address);
        await EditAsync(http, opened, Waffles());

        Assert.Equal(HttpStatusCode.Conflict, await EditAsync(http, opened, Pancakes()));
        Assert.Equal(HttpStatusCode.Conflict, await EditAsync(http, opened, Titled("Something new")));
        AssertSame(Waffles(), (await OpenAsync(http, address)).Recipe);
    }

    [Fact]
    public async Task Invalid_edits_are_not_saved()
    {
        var http = app.SignedIn();
        var address = await AddAsync(http, Pancakes());
        var opened = await OpenAsync(http, address);

        Assert.Equal(HttpStatusCode.BadRequest, await EditAsync(http, opened, Titled("")));
        Assert.Equal(HttpStatusCode.BadRequest, (await SendEditAsync(http, opened.Id, null, Waffles())).StatusCode);
        AssertSame(Pancakes(), (await OpenAsync(http, address)).Recipe);
    }

    [Fact]
    public async Task Repeated_titles_get_numbers()
    {
        var http = app.SignedIn();
        Assert.EndsWith("/pancakes", await AddAsync(http, Pancakes()), StringComparison.Ordinal);
        Assert.EndsWith("/pancakes-2", await AddAsync(http, Titled("Pancakes 2")), StringComparison.Ordinal);
        Assert.EndsWith("/pancakes-3", await AddAsync(http, Titled("PANCAKES!")), StringComparison.Ordinal);
        Assert.EndsWith("/pancakes", await AddAsync(app.SignedIn(), Pancakes()), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Recipes_added_at_the_same_moment_get_different_addresses()
    {
        var http = app.SignedIn();
        var addresses = await Task.WhenAll(Enumerable.Range(0, 3).Select(_ => AddAsync(http, Pancakes())));
        Assert.Equal(3, addresses.Distinct().Count());
    }

    [Fact]
    public async Task Adding_a_recipe_again_replaces_it()
    {
        var http = app.SignedIn();
        var id = Guid.CreateVersion7();
        var added = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => http.SendRecipeAsync(Titled("Suop"), id)));
        Assert.All(added, response => Assert.Equal(HttpStatusCode.Created, response.StatusCode));
        var first = Assert.Single(added.Select(response => response.Headers.Location!.OriginalString).Distinct());
        Assert.EndsWith("/suop", first, StringComparison.Ordinal);

        // With another title it gets another address, and the first one still works.
        var again = await http.SendRecipeAsync(Titled("Soup"), id);
        Assert.EndsWith("/soup", again.Headers.Location!.OriginalString, StringComparison.Ordinal);
        Assert.Single((await ListAsync(http)).AsArray());
        var opened = await OpenAsync(http, first);
        Assert.Equal(($"{id}", "soup"), (opened.Id, opened.Slug));
        AssertSame(Titled("Soup"), opened.Recipe);

        // Someone else can't replace it.
        var other = app.SignedIn();
        Assert.Equal(HttpStatusCode.Conflict, (await other.SendRecipeAsync(Titled("Mine"), id)).StatusCode);
        AssertSame(new JsonArray(), await ListAsync(other));
        AssertSame(Titled("Soup"), (await OpenAsync(http, first)).Recipe);
        Assert.Equal(HttpStatusCode.BadRequest, (await http.SendRecipeAsync(Pancakes(), Guid.NewGuid())).StatusCode);
    }

    [Fact]
    public async Task Two_people_cannot_add_a_recipe_with_the_same_ID_at_the_same_moment()
    {
        var (ada, grace) = (app.SignedIn(), app.SignedIn());
        for (var round = 0; round < 10; round++)
        {
            var id = Guid.CreateVersion7();
            var added = await Task.WhenAll(ada.SendRecipeAsync(Pancakes(), id), grace.SendRecipeAsync(Pancakes(), id));
            Assert.Equal([HttpStatusCode.Created, HttpStatusCode.Conflict], added.Select(response => response.StatusCode).Order());
        }
    }

    [Fact]
    public async Task Earlier_addresses_still_lead_to_a_renamed_recipe()
    {
        var http = app.SignedIn();
        var first = await AddAsync(http, Titled("Soup"));
        var opened = await OpenAsync(http, first);
        await EditAsync(http, opened, Titled("Stew"));

        var renamed = await OpenAsync(http, first);
        Assert.Equal((opened.Id, "stew"), (renamed.Id, renamed.Slug));
        Assert.EndsWith("/soup-2", await AddAsync(http, Titled("Soup")), StringComparison.Ordinal); // Never takes over a shared link.

        await EditAsync(http, renamed, Titled("Soup"));
        Assert.Equal("soup", (await OpenAsync(http, first)).Slug);
    }

    [Fact]
    public async Task Editing_without_renaming_keeps_the_address()
    {
        var http = app.SignedIn();
        var first = await OpenAsync(http, await AddAsync(http, Pancakes()));
        var address = await AddAsync(http, Pancakes());
        await http.DeleteAsync($"{Address}/{first.Id}"); // Frees "pancakes".

        await EditAsync(http, await OpenAsync(http, address), Titled("Pancakes!"));
        Assert.Equal("pancakes-2", (await OpenAsync(http, address)).Slug);
    }

    [Fact]
    public async Task Addresses_work_in_other_alphabets_and_with_capitals()
    {
        var http = app.SignedIn();
        var username = await UsernameAsync(http);
        await AddAsync(http, Titled("麻婆豆腐"));
        await AddAsync(http, Pancakes());

        AssertSame(Titled("麻婆豆腐"), (await OpenAsync(http, $"{Address}/{username}/麻婆豆腐")).Recipe);
        Assert.Equal(HttpStatusCode.OK, (await http.GetAsync($"{Address}/{username.ToUpperInvariant()}/PanCakes")).StatusCode);
    }

    [Fact]
    public async Task Deleting_removes_only_that_recipe()
    {
        var http = app.SignedIn();
        var address = await AddAsync(http, Pancakes());
        var kept = await AddAsync(http, Waffles());
        var opened = await OpenAsync(http, address);

        Assert.Equal(HttpStatusCode.NoContent, (await http.DeleteAsync($"{Address}/{opened.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await http.GetAsync(address)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await http.DeleteAsync($"{Address}/{opened.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, await EditAsync(http, opened, Pancakes()));
        AssertSame(Waffles(), (await OpenAsync(http, kept)).Recipe);
    }

    [Fact]
    public async Task Other_people_cannot_see_or_change_a_recipe()
    {
        var owner = app.SignedIn();
        var address = await AddAsync(owner, Pancakes());
        var opened = await OpenAsync(owner, address);

        var other = app.SignedIn();
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync(address)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await other.GetAsync($"{Address}/{await UsernameAsync(owner)}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, await EditAsync(other, opened, Waffles()));
        Assert.Equal(HttpStatusCode.NotFound, (await other.DeleteAsync($"{Address}/{opened.Id}")).StatusCode);
        AssertSame(Pancakes(), (await OpenAsync(owner, address)).Recipe);
        AssertSame(new JsonArray(), await ListAsync(other));
    }

    [Fact]
    public async Task The_owner_and_address_cannot_be_chosen_in_the_request()
    {
        var recipe = Pancakes();
        recipe["ownerId"] = Guid.Empty.ToString();
        recipe["slug"] = "mine";
        var http = app.SignedIn();
        Assert.EndsWith("/pancakes", await AddAsync(http, recipe), StringComparison.Ordinal);
        Assert.Single(await ListAsync(http));
    }

    [Fact]
    public async Task Someone_who_is_not_signed_in_gets_no_recipes()
    {
        var http = app.SignedOut();
        Assert.Equal(HttpStatusCode.Unauthorized, (await http.GetAsync($"{Address}/ada")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await http.GetAsync($"{Address}/ada/soup")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await http.SendRecipeAsync(Pancakes())).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await http.DeleteAsync($"{Address}/{Guid.Empty}")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await SendEditAsync(http, $"{Guid.Empty}", "2026-01-01T00:00:00Z", Pancakes())).StatusCode);
    }

    [Theory]
    [InlineData("/", "no-cache")]
    [InlineData("/recipes/new", "no-cache")]
    [InlineData("/api/me", "no-store")]
    [InlineData("/assets/made-up.js", "public, max-age=31536000, immutable")]
    public async Task Browsers_only_keep_files_whose_names_change(string path, string cacheControl)
    {
        var response = await app.SignedOut().GetAsync(path);
        var policy = CacheControlHeaderValue.Parse(cacheControl);
        Assert.Equal(policy, response.Headers.CacheControl);
        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("same-origin", response.Headers.GetValues("Referrer-Policy").Single());
    }

    [Fact]
    public async Task Sessions_from_before_usernames_end()
    {
        var http = app.SignedInAs(new("sub", Guid.CreateVersion7().ToString()), new("name", "Ada"));
        AssertSame(new JsonObject { ["name"] = null, ["username"] = null }, await http.GetFromJsonAsync<JsonObject>("/api/me"));
    }

    public static TheoryData<string, string?> InvalidFields => new()
    {
        { "title", null },
        { "title", "\"  \"" },
        { "title", Text(201) },
        { "description", Text(2001) },
        { "tags", null },
        { "tags", "[null]" },
        { "tags", """[" "]""" },
        { "tags", $"[{Text(31)}]" },
        { "tags", $"[{string.Join(',', Enumerable.Range(1, 21).Select(number => $"\"{number}\""))}]" },
        { "servings", null }, // Macros need it.
        { "servings", "0" },
        { "servings", "1001" },
        { "macros", "{}" },
        { "macros", """{ "calories": 320, "protein": 9, "carbs": 48 }""" },
        { "macros", """{ "calories": -1, "protein": 9, "carbs": 48, "fat": 9 }""" },
        { "macros", """{ "calories": 10001, "protein": 9, "carbs": 48, "fat": 9 }""" },
        { "macros", """{ "calories": 320.5, "protein": 9, "carbs": 48, "fat": 9 }""" },
        { "macros", """{ "calories": 320, "protein": 1000.1, "carbs": 48, "fat": 9 }""" },
        { "macros", """{ "calories": 320, "protein": 9, "carbs": -0.1, "fat": 9 }""" },
        { "macros", """{ "calories": 320, "protein": 9, "carbs": 48, "fat": 1000.1 }""" },
        { "ingredients", null },
        { "ingredients", "[null]" },
        { "ingredients", """[{ "name": " " }]""" },
        { "ingredients", $$"""[{ "name": {{Text(201)}} }]""" },
        { "ingredients", """[{ "name": "Flour", "amount": 0 }]""" },
        { "ingredients", """[{ "name": "Flour", "amount": 100000 }]""" },
        { "ingredients", """[{ "name": "Flour", "unit": "bucket" }]""" },
        { "ingredients", """[{ "name": "Salt", "amount": 1, "toTaste": true }]""" },
        { "ingredients", """[{ "name": "Salt", "unit": "pinch", "amountText": "a little" }]""" },
        { "ingredients", """[{ "name": "Salt", "amountText": "a little", "toTaste": true }]""" },
        { "ingredients", $$"""[{ "name": "Salt", "amountText": {{Text(101)}} }]""" },
        { "ingredients", $"[{string.Join(',', Enumerable.Repeat("""{ "name": "Flour" }""", 101))}]" },
        { "steps", null },
        { "steps", "[null]" },
        { "steps", """[" "]""" },
        { "steps", $"[{Text(2001)}]" },
        { "steps", $"[{string.Join(',', Enumerable.Repeat("\"Stir.\"", 101))}]" },
    };

    private static string Text(int length) => $"\"{new string('a', length)}\"";

    [Theory]
    [MemberData(nameof(InvalidFields))]
    public async Task Invalid_recipes_are_not_saved(string field, string? json)
    {
        var recipe = Pancakes();
        recipe[field] = json is null ? null : JsonNode.Parse(json);
        var http = app.SignedIn();

        Assert.Equal(HttpStatusCode.BadRequest, (await http.SendRecipeAsync(recipe)).StatusCode);
        AssertSame(new JsonArray(), await ListAsync(http));
    }

    [Fact]
    public async Task Very_large_requests_are_refused()
    {
        // The in-memory server ignores size limits, so this needs a real one.
        await using var server = new RecipesFactory();
        server.UseKestrel(0);
        server.StartServer();

        // Waits for the server's answer before sending the content, because the server hangs up when it refuses.
        using var handler = new SocketsHttpHandler { Expect100ContinueTimeout = TimeSpan.FromSeconds(30), UseCookies = false };
        using var http = new HttpClient(handler) { BaseAddress = server.ClientOptions.BaseAddress };
        http.DefaultRequestHeaders.ExpectContinue = true;
        http.DefaultRequestHeaders.Add("Cookie", server.SignedIn().DefaultRequestHeaders.GetValues("Cookie"));

        await AddAsync(http, Pancakes());
        using var tooLarge = new StringContent(new string(' ', 2 * 1024 * 1024), Encoding.UTF8, "application/json");
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, (await http.PostAsync(Address, tooLarge)).StatusCode);

        using var newMeal = new StringContent(new string(' ', 20 * 1024), Encoding.UTF8, "application/json");
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, (await http.PostAsync("/api/meals", newMeal)).StatusCode);
        using var changedMeal = new StringContent(new string(' ', 20 * 1024), Encoding.UTF8, "application/json");
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, (await http.PutAsync($"/api/meals/{Guid.Empty}", changedMeal)).StatusCode);
    }

    [Theory]
    [InlineData("text/plain")]
    [InlineData("application/x-www-form-urlencoded")]
    public async Task Other_sites_cannot_send_a_recipe_with_a_form(string type)
    {
        using var content = new StringContent(new JsonObject { ["id"] = Guid.CreateVersion7(), ["recipe"] = Pancakes() }.ToJsonString(), Encoding.UTF8, type);
        var http = app.SignedIn();
        Assert.False((await http.PostAsync(Address, content)).IsSuccessStatusCode);
        AssertSame(new JsonArray(), await ListAsync(http));
    }
}
