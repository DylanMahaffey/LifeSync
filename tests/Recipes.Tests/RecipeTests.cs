using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Recipes.Data;

namespace Recipes.Tests;

public class RecipeTests(RecipesFactory app) : IClassFixture<RecipesFactory>
{
    private const string Address = "/api/recipes";

    private static JsonObject Pancakes() => new()
    {
        ["title"] = "Pancakes",
        ["description"] = "For a slow morning",
        ["taste"] = "both",
        ["method"] = "cooking",
        ["cuisine"] = "american",
        ["servings"] = 4,
        ["ingredients"] = new JsonArray(
            Ingredient("Flour", amount: 1.5, unit: "cup"),
            Ingredient("Eggs", amount: 2),
            Ingredient("Berries", amountText: "a handful", optional: true),
            Ingredient("Salt", toTaste: true)),
        ["steps"] = new JsonArray("Mix everything.", "Fry."),
    };

    private static JsonObject Ingredient(string name, double? amount = null, string? unit = null, string? amountText = null,
        bool toTaste = false, bool optional = false) => new()
        {
            ["amount"] = amount,
            ["unit"] = unit,
            ["amountText"] = amountText,
            ["toTaste"] = toTaste,
            ["optional"] = optional,
            ["name"] = name,
        };

    private static async Task<string> AddAsync(HttpClient http, JsonObject recipe)
    {
        var response = await http.PostAsJsonAsync(Address, recipe);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var id = (await response.Content.ReadFromJsonAsync<JsonObject>())!["id"]!.GetValue<string>();
        Assert.Equal($"{Address}/{id}", response.Headers.Location!.OriginalString);
        return id;
    }

    private static void AssertSame(JsonNode expected, JsonNode? actual) =>
        Assert.True(JsonNode.DeepEquals(expected, actual), $"Expected {expected}\nbut got {actual}");

    [Fact]
    public async Task A_recipe_comes_back_as_it_was_saved()
    {
        var http = app.SignedIn();
        var id = await AddAsync(http, Pancakes());

        var expected = Pancakes();
        expected["id"] = id;
        AssertSame(expected, await http.GetFromJsonAsync<JsonObject>($"{Address}/{id}"));
        Assert.Equal(7, Guid.Parse(id).Version);
    }

    [Fact]
    public async Task Only_a_title_taste_and_method_are_needed()
    {
        var http = app.SignedIn();
        var id = await AddAsync(http, new()
        {
            ["title"] = "  Toast ",
            ["description"] = " ",
            ["taste"] = "savory",
            ["method"] = "baking",
            ["ingredients"] = new JsonArray(),
            ["steps"] = new JsonArray(),
        });

        AssertSame(
            new JsonObject
            {
                ["id"] = id,
                ["title"] = "Toast",
                ["description"] = null,
                ["taste"] = "savory",
                ["method"] = "baking",
                ["cuisine"] = null,
                ["servings"] = null,
                ["ingredients"] = new JsonArray(),
                ["steps"] = new JsonArray(),
            },
            await http.GetFromJsonAsync<JsonObject>($"{Address}/{id}"));
    }

    [Fact]
    public async Task Recipes_saved_before_ingredients_had_options_still_open()
    {
        var http = app.SignedIn();
        var id = await AddAsync(http, Pancakes());
        await using (var scope = app.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<RecipesDbContext>().Database.ExecuteSqlAsync(
                $$"""
                UPDATE "Recipes" SET "Ingredients" = '[{"Amount": 1.5, "Unit": "Cup", "Name": "Flour"}]'
                WHERE "Id" = {{Guid.Parse(id)}}
                """);
        }

        var recipe = await http.GetFromJsonAsync<JsonObject>($"{Address}/{id}");
        AssertSame(new JsonArray(Ingredient("Flour", amount: 1.5, unit: "cup")), recipe!["ingredients"]);
    }

    [Fact]
    public async Task The_list_shows_the_newest_recipe_first()
    {
        var http = app.SignedIn();
        AssertSame(new JsonArray(), await http.GetFromJsonAsync<JsonArray>(Address));

        var older = await AddAsync(http, Pancakes());
        var waffles = Pancakes();
        waffles["title"] = "Waffles";
        var newer = await AddAsync(http, waffles);

        AssertSame(
            new JsonArray(Summary(newer, "Waffles"), Summary(older, "Pancakes")),
            await http.GetFromJsonAsync<JsonArray>(Address));

        static JsonObject Summary(string id, string title) => new()
        {
            ["id"] = id,
            ["title"] = title,
            ["taste"] = "both",
            ["method"] = "cooking",
            ["cuisine"] = "american",
        };
    }

    [Fact]
    public async Task Other_people_cannot_see_a_recipe()
    {
        var id = await AddAsync(app.SignedIn(), Pancakes());

        var other = app.SignedIn();
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"{Address}/{id}")).StatusCode);
        AssertSame(new JsonArray(), await other.GetFromJsonAsync<JsonArray>(Address));
    }

    [Fact]
    public async Task The_owner_cannot_be_chosen_in_the_request()
    {
        var recipe = Pancakes();
        recipe["ownerId"] = Guid.Empty.ToString();
        var http = app.SignedIn();
        await AddAsync(http, recipe);
        Assert.Single((await http.GetFromJsonAsync<JsonArray>(Address))!);
    }

    [Fact]
    public async Task Someone_who_is_not_signed_in_gets_no_recipes()
    {
        var http = app.SignedOut();
        Assert.Equal(HttpStatusCode.Unauthorized, (await http.GetAsync(Address)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await http.GetAsync($"{Address}/{Guid.Empty}")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await http.PostAsJsonAsync(Address, Pancakes())).StatusCode);
    }

    public static TheoryData<string, string?> InvalidFields => new()
    {
        { "title", null },
        { "title", "\"  \"" },
        { "title", Text(201) },
        { "description", Text(2001) },
        { "taste", null },
        { "taste", "\"sour\"" },
        { "taste", "1" },
        { "method", null },
        { "cuisine", "\"space\"" },
        { "servings", "0" },
        { "servings", "1001" },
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

        Assert.Equal(HttpStatusCode.BadRequest, (await http.PostAsJsonAsync(Address, recipe)).StatusCode);
        AssertSame(new JsonArray(), await http.GetFromJsonAsync<JsonArray>(Address));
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
    }

    [Theory]
    [InlineData("text/plain")]
    [InlineData("application/x-www-form-urlencoded")]
    public async Task Other_sites_cannot_send_a_recipe_with_a_form(string type)
    {
        using var content = new StringContent(Pancakes().ToJsonString(), Encoding.UTF8, type);
        var http = app.SignedIn();
        Assert.False((await http.PostAsync(Address, content)).IsSuccessStatusCode);
        AssertSame(new JsonArray(), await http.GetFromJsonAsync<JsonArray>(Address));
    }
}
