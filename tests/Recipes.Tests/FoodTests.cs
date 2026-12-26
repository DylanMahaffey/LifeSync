using System.Net;
using System.Net.Http.Json;
using Recipes.Foods;

namespace Recipes.Tests;

public class FoodTests(RecipesFactory app) : IClassFixture<RecipesFactory>
{
    private static string Address(string search) => $"/api/foods?search={Uri.EscapeDataString(search)}";

    private async Task<List<Food>> FindAsync(string search) =>
        (await app.SignedIn().GetFromJsonAsync<List<Food>>(Address(search), TestContext.Current.CancellationToken))!;

    [Theory]
    [InlineData("garlic", "Garlic, raw")]
    [InlineData("olive oil", "Oil, olive, salad or cooking")]
    [InlineData("Extra-virgin OLIVE oil", "Oil, olive, salad or cooking")]
    [InlineData("egg yolks", "Egg, yolk, raw, fresh")]
    [InlineData("tomatoes", "Tomatoes, red, ripe, raw, year round average")]
    [InlineData("milk", "Milk, whole, 3.25% milkfat, with added vitamin D")]
    [InlineData("all-purpose flour", "Wheat flour, white, all-purpose, unenriched")]
    [InlineData("strawberry", "Strawberries, raw")]
    [InlineData("purslané", "Purslane, raw")]
    [InlineData("salt", "Salt, table")]
    [InlineData("parsl", "Parsley, fresh")]
    public async Task The_best_match_comes_first(string search, string food) =>
        Assert.Equal(food, (await FindAsync(search))[0].Name);

    [Fact]
    public async Task A_food_has_its_macros_and_what_its_measures_weigh()
    {
        var garlic = (await FindAsync("garlic"))[0];

        Assert.Equal((149, 6.36m, 33.06m, 0.5m), (garlic.Calories, garlic.Protein, garlic.Carbs, garlic.Fat));
        Assert.Equal((136, 3), (garlic.Weights["cup"], garlic.Weights["clove"]));
    }

    [Fact]
    public async Task There_are_never_too_many_results() => Assert.Equal(20, (await FindAsync("raw")).Count);

    [Theory]
    [InlineData("mascarpone")]
    [InlineData("!?")]
    [InlineData("麻婆豆腐")]
    public async Task An_unknown_food_has_no_results(string search) => Assert.Empty(await FindAsync(search));

    [Fact]
    public async Task A_search_needs_a_text_of_a_normal_length()
    {
        var http = app.SignedIn();
        foreach (var address in new[] { "/api/foods", Address(" "), Address(new string('a', 201)) })
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await http.GetAsync(address, TestContext.Current.CancellationToken)).StatusCode);
        }
    }

    [Fact]
    public async Task Only_people_who_are_signed_in_can_search() => Assert.Equal(
        HttpStatusCode.Unauthorized, (await app.SignedOut().GetAsync(Address("garlic"), TestContext.Current.CancellationToken)).StatusCode);
}
