using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;

namespace Recipes.Tests;

public class CalculatedMacrosTests(RecipesFactory app) : IClassFixture<RecipesFactory>
{
    private const string Address = "/api/recipes";

    // For 100 grams, the USDA says: garlic has 149 calories, 6.36 g protein, 33.06 g carbs and 0.5 g fat. Olive oil has
    // 884 calories and 100 g fat.
    private const int Garlic = 169230;
    private const int OliveOil = 171413;
    private const int Salt = 173468;

    private static JsonObject Ingredient(string name, JsonNode? food, bool optional = false) =>
        new() { ["name"] = name, ["optional"] = optional, ["food"] = food };

    private static JsonObject Food(int id, double? grams) => new() { ["id"] = id, ["label"] = null, ["grams"] = grams };

    /// <summary>What a tub of mascarpone says about 30 grams.</summary>
    private static JsonObject Label(double? grams) => new()
    {
        ["id"] = null,
        ["label"] = new JsonObject { ["grams"] = 30, ["calories"] = 120, ["protein"] = 1.5, ["carbs"] = 1, ["fat"] = 12.5 },
        ["grams"] = grams,
    };

    private static JsonObject Recipe(params JsonObject[] ingredients) => new()
    {
        ["title"] = "Garlic oil",
        ["tags"] = new JsonArray(),
        ["servings"] = 2,
        ["ingredients"] = new JsonArray([.. ingredients]),
        ["steps"] = new JsonArray(),
    };

    private static async Task<JsonObject> SaveAndOpenAsync(HttpClient http, JsonObject recipe)
    {
        var response = await http.PostAsJsonAsync(Address, recipe);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await http.GetFromJsonAsync<JsonObject>(response.Headers.Location))!;
    }

    private static void AssertSame(string expected, JsonNode? actual) =>
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(expected), actual), $"Expected {expected}\nbut got {actual}");

    [Fact]
    public async Task Macros_are_calculated_for_one_serving()
    {
        var recipe = await SaveAndOpenAsync(app.SignedIn(), Recipe(
            Ingredient("Garlic", Food(Garlic, 30)), Ingredient("Oil", Food(OliveOil, 13.5)), Ingredient("Salt", Food(Salt, null))));

        // (149 * 0.3 + 884 * 0.135) / 2 is 82.02 calories.
        AssertSame("""{ "calories": 82, "protein": 1.0, "carbs": 5.0, "fat": 6.8 }""", recipe["macros"]);
        AssertSame($$"""{ "id": {{OliveOil}}, "label": null, "grams": 13.5 }""", recipe["ingredients"]![1]!["food"]);
        Assert.Equal(
            ["Garlic, raw", "Oil, olive, salad or cooking", "Salt, table"],
            recipe["foods"]!.AsArray().Select(food => food!["name"]!.GetValue<string>()));
        Assert.Empty(recipe["macrosWithOptional"]!.AsArray());
    }

    [Fact]
    public async Task A_food_that_is_not_in_the_data_is_calculated_from_its_label()
    {
        var recipe = await SaveAndOpenAsync(app.SignedIn(), Recipe(Ingredient("Mascarpone", Label(250)), Ingredient("Garlic", Food(Garlic, 30))));

        // (120 * 250 / 30 + 149 * 0.3) / 2 is 522.35 calories.
        AssertSame("""{ "calories": 522, "protein": 7.2, "carbs": 9.1, "fat": 52.2 }""", recipe["macros"]);
        AssertSame(Label(250).ToJsonString(), recipe["ingredients"]![0]!["food"]);
        Assert.Single(recipe["foods"]!.AsArray());
    }

    [Fact]
    public async Task Optional_ingredients_are_shown_apart_if_they_add_more_than_5_calories()
    {
        var recipe = await SaveAndOpenAsync(app.SignedIn(), Recipe(
            Ingredient("Garlic", Food(Garlic, 100)),
            Ingredient("Oil", Food(OliveOil, 10), optional: true),
            Ingredient("More garlic", Food(Garlic, 6.8), optional: true), // 5.07 calories in a serving.
            Ingredient("A little garlic", Food(Garlic, 6.7), optional: true), // 4.99 calories in a serving.
            Ingredient("Salt", Food(Salt, null), optional: true),
            Ingredient("Basil", null, optional: true)));

        AssertSame("""{ "calories": 75, "protein": 3.2, "carbs": 16.5, "fat": 0.3 }""", recipe["macros"]);
        AssertSame(
            """
            [
              { "name": "Oil", "macros": { "calories": 119, "protein": 3.2, "carbs": 16.5, "fat": 5.3 } },
              { "name": "More garlic", "macros": { "calories": 80, "protein": 3.4, "carbs": 17.7, "fat": 0.3 } }
            ]
            """,
            recipe["macrosWithOptional"]);
    }

    [Fact]
    public async Task Calculated_macros_change_with_the_recipe_and_can_be_typed_in_instead()
    {
        var http = app.SignedIn();
        var recipe = Recipe(Ingredient("Garlic", Food(Garlic, 100)));
        var opened = await SaveAndOpenAsync(http, recipe);

        recipe["servings"] = 1;
        opened = await EditAndOpenAsync();
        Assert.Equal(149, opened["macros"]!["calories"]!.GetValue<int>());

        recipe["ingredients"] = new JsonArray(Ingredient("Garlic", null));
        recipe["macros"] = new JsonObject { ["calories"] = 150, ["protein"] = 6, ["carbs"] = 33, ["fat"] = 1 };
        opened = await EditAndOpenAsync();
        Assert.Equal(150, opened["macros"]!["calories"]!.GetValue<int>());
        Assert.Null(opened["ingredients"]![0]!["food"]);
        Assert.Empty(opened["foods"]!.AsArray());

        async Task<JsonObject> EditAndOpenAsync()
        {
            var edit = new JsonObject { ["updatedAtUtc"] = opened["updatedAtUtc"]!.DeepClone(), ["recipe"] = recipe.DeepClone() };
            var response = await http.PutAsJsonAsync($"{Address}/{opened["id"]}", edit);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            return (await http.GetFromJsonAsync<JsonObject>($"{Address}/{opened["username"]}/{opened["slug"]}"))!;
        }
    }

    [Fact]
    public async Task The_last_food_of_each_ingredient_is_remembered_for_its_owner()
    {
        var http = app.SignedIn();
        await SaveAndOpenAsync(http, Recipe(OneGarlic("Garlic", 3, "clove"), OneGarlic("garlic", 100, "cup"), Ingredient("Cheese", Label(9))));
        await SaveAndOpenAsync(http, Recipe(OneGarlic("GARLIC", 4, "clove")));
        var withoutMacros = Recipe(Ingredient("Garlic", null), Ingredient("Bread", null));
        await SaveAndOpenAsync(http, withoutMacros);

        var used = (await http.GetFromJsonAsync<JsonObject>("/api/ingredients", TestContext.Current.CancellationToken))!;
        Assert.Equal(
            [("GARLIC", 4m), ("garlic", 100m), ("Cheese", 9m)],
            used["ingredients"]!.AsArray().Select(each => (each!["name"]!.GetValue<string>(), each["food"]!["grams"]!.GetValue<decimal>())));
        Assert.Equal("Garlic, raw", Assert.Single(used["foods"]!.AsArray())!["name"]!.GetValue<string>());

        var other = (await app.SignedIn().GetFromJsonAsync<JsonObject>("/api/ingredients", TestContext.Current.CancellationToken))!;
        Assert.Empty(other["ingredients"]!.AsArray());
        Assert.Equal(HttpStatusCode.Unauthorized, (await app.SignedOut().GetAsync("/api/ingredients", TestContext.Current.CancellationToken)).StatusCode);

        static JsonObject OneGarlic(string name, double grams, string unit) =>
            With(With(Ingredient(name, Food(Garlic, grams)), "amount", 1), "unit", unit);
    }

    public static TheoryData<string, string, string?> Mistakes => new()
    {
        { "no weight", Foods(Food(Garlic, null)), null },
        { "a weight of 0", Foods(Food(Garlic, 0)), null },
        { "a weight above the limit", Foods(Food(Garlic, 100_001)), null },
        { "an unknown food", Foods(Food(1, 100)), null },
        { "no food or label", """[{ "name": "Garlic", "food": { "grams": 5 } }]""", null },
        { "a food and a label", Foods(With(Label(5), "id", Garlic)), null },
        { "a label without a weight", Foods(Label(null)), null },
        { "a label for 0 grams", Foods(With(Label(5), "label", Changed("grams", 0))), null },
        { "a label without grams", Foods(With(Label(5), "label", Changed("grams", null))), null },
        { "a label without calories", Foods(With(Label(5), "label", Changed("calories", null))), null },
        { "a label with too much fat", Foods(With(Label(5), "label", Changed("fat", 1000.1))), null },
        { "an ingredient without a food", Foods(Food(Garlic, 100), null), null },
        { "only optional ingredients", $$"""[{ "name": "Garlic", "optional": true, "food": { "id": {{Garlic}}, "grams": 5 } }]""", null },
        { "a missing ingredient", $$"""[{ "name": "Garlic", "food": { "id": {{Garlic}}, "grams": 5 } }, null]""", null },
        { "more than fits", Foods(Food(OliveOil, 100_000)), null },
        { "macros that are also typed in", Foods(Food(Garlic, 100)), """{ "calories": 1, "protein": 1, "carbs": 1, "fat": 1 }""" },
    };

    private static JsonObject With(JsonObject json, string name, JsonNode? value)
    {
        json[name] = value;
        return json;
    }

    private static JsonObject Changed(string name, JsonNode? value) =>
        With(Label(null)["label"]!.DeepClone().AsObject(), name, value);

    private static string Foods(params JsonObject?[] foods) =>
        new JsonArray([.. foods.Select(food => Ingredient("Garlic", food))]).ToJsonString();

    [Theory]
    [MemberData(nameof(Mistakes))]
    public async Task What_cannot_be_calculated_is_not_saved(string mistake, string ingredients, string? macros)
    {
        var recipe = Recipe();
        recipe["ingredients"] = JsonNode.Parse(ingredients);
        recipe["macros"] = macros is null ? null : JsonNode.Parse(macros);
        var response = await app.SignedIn().PostAsJsonAsync(Address, recipe, TestContext.Current.CancellationToken);
        Assert.True(response.StatusCode == HttpStatusCode.BadRequest, $"{mistake}: {response.StatusCode}");
    }

    [Fact]
    public async Task The_answer_says_why_a_recipe_is_refused()
    {
        var http = app.SignedIn();
        var tooHigh = Recipe(Ingredient("Oil", Food(OliveOil, 100_000)));
        var added = await http.PostAsJsonAsync(Address, tooHigh, TestContext.Current.CancellationToken);
        await AssertReasonAsync(added);

        var opened = await SaveAndOpenAsync(http, Recipe(Ingredient("Oil", Food(OliveOil, 10))));
        var edit = new JsonObject { ["updatedAtUtc"] = opened["updatedAtUtc"]!.DeepClone(), ["recipe"] = tooHigh.DeepClone() };
        await AssertReasonAsync(await http.PutAsJsonAsync($"{Address}/{opened["id"]}", edit, TestContext.Current.CancellationToken));

        static async Task AssertReasonAsync(HttpResponseMessage response)
        {
            var errors = (await response.Content.ReadFromJsonAsync<JsonObject>())!["errors"]!.AsObject();
            Assert.Equal(
                "The calculated macros are too high. Check the weights and the number of servings.",
                Assert.Single(Assert.Single(errors).Value!.AsArray())!.GetValue<string>());
        }
    }

    [Fact]
    public async Task Calculated_macros_need_the_number_of_servings()
    {
        var recipe = Recipe(Ingredient("Garlic", Food(Garlic, 100)));
        recipe["servings"] = null;
        Assert.Equal(HttpStatusCode.BadRequest, (await app.SignedIn().PostAsJsonAsync(Address, recipe, TestContext.Current.CancellationToken)).StatusCode);
    }
}
