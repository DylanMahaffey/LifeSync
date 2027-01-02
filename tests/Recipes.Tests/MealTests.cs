using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

namespace Recipes.Tests;

public class MealTests(RecipesFactory app) : IClassFixture<RecipesFactory>
{
    private const string Address = "/api/meals";

    private static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);

    private static DateOnly MondayOf(DateOnly date) => date.AddDays(-(((int)date.DayOfWeek + 6) % 7));

    private static Task<HttpResponseMessage> SendAsync(
        HttpClient http, string? name, string? time = null, Guid? recipeId = null, DateOnly? date = null, Guid? id = null) =>
        http.PostAsJsonAsync(Address, new { id = id ?? Guid.CreateVersion7(), date = date ?? Today, meal = new { name, time, recipeId } },
            TestContext.Current.CancellationToken);

    private static async Task<Guid> AddAsync(HttpClient http, string name, string? time = null, Guid? recipeId = null, DateOnly? date = null)
    {
        var id = Guid.CreateVersion7();
        Assert.Equal(HttpStatusCode.Created, (await SendAsync(http, name, time, recipeId, date, id)).StatusCode);
        return id;
    }

    private static Task<HttpResponseMessage> EditAsync(HttpClient http, Guid id, string name, string? time = null, Guid? recipeId = null) =>
        http.PutAsJsonAsync($"{Address}/{id}", new { name, time, recipeId }, TestContext.Current.CancellationToken);

    /// <summary>The meals of the two weeks from the start of this week on.</summary>
    private static async Task<List<MealDetails>> ListAsync(HttpClient http, DateOnly? from = null) =>
        (await http.GetFromJsonAsync<List<MealDetails>>($"{Address}?from={from ?? MondayOf(Today):O}", TestContext.Current.CancellationToken))!;

    /// <summary>Adds a recipe and returns its ID.</summary>
    private static async Task<Guid> AddRecipeAsync(HttpClient http, string title)
    {
        var id = Guid.CreateVersion7();
        var saved = await http.SendRecipeAsync(Recipe(title), id);
        Assert.Equal(HttpStatusCode.Created, saved.StatusCode);
        return id;
    }

    private static object Recipe(string title) => new { title, tags = Array.Empty<string>(), ingredients = Array.Empty<object>(), steps = Array.Empty<string>() };

    private static async Task RefusesAsync(string reason, HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains(reason, await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Meals_with_a_time_come_first_and_the_others_in_the_order_they_were_added()
    {
        var http = app.SignedIn();
        await AddAsync(http, "Tomorrow", date: Today.AddDays(1));
        await AddAsync(http, " Leftovers ");
        await AddAsync(http, "Late", "20:15");
        await AddAsync(http, "Apples");
        await AddAsync(http, "Early", "07:00");

        var meals = await ListAsync(http);
        Assert.Equal(["Early", "Late", "Leftovers", "Apples", "Tomorrow"], meals.Select(meal => meal.Name));
        Assert.Equal([new(7, 0), new(20, 15), null, null, null], meals.Select(meal => meal.Time));
        Assert.Equal([Today, Today, Today, Today, Today.AddDays(1)], meals.Select(meal => meal.Date));
    }

    [Fact]
    public async Task The_list_has_two_weeks()
    {
        var http = app.SignedIn();
        await AddAsync(http, "Soup");
        Assert.Single(await ListAsync(http, Today));
        Assert.Single(await ListAsync(http, Today.AddDays(-13)));
        Assert.Empty(await ListAsync(http, Today.AddDays(-14)));
        Assert.Empty(await ListAsync(http, Today.AddDays(1)));
        Assert.Equal(HttpStatusCode.BadRequest,
            (await http.GetAsync($"{Address}?from=9999-12-31", TestContext.Current.CancellationToken)).StatusCode);
    }

    [Fact]
    public async Task A_meal_can_be_changed_and_deleted()
    {
        var http = app.SignedIn();
        var id = await AddAsync(http, "Soup", "18:30");
        Assert.Equal(HttpStatusCode.OK, (await EditAsync(http, id, "Stew")).StatusCode);
        Assert.Equal(new MealDetails(id, Today, null, "Stew", null),
            await http.GetFromJsonAsync<MealDetails>($"{Address}/{id}", TestContext.Current.CancellationToken));

        Assert.Equal(HttpStatusCode.NoContent, (await http.DeleteAsync($"{Address}/{id}", TestContext.Current.CancellationToken)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await http.DeleteAsync($"{Address}/{id}", TestContext.Current.CancellationToken)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await EditAsync(http, id, "Soup")).StatusCode);
        Assert.Empty(await ListAsync(http));
    }

    [Fact]
    public async Task A_meal_follows_its_recipe_and_keeps_the_last_title_when_that_is_deleted()
    {
        var http = app.SignedIn();
        var (recipeId, otherId) = (await AddRecipeAsync(http, "Suop"), await AddRecipeAsync(http, "Cake"));
        await AddAsync(http, "Suop", recipeId: recipeId);
        await AddAsync(http, "Cake", recipeId: otherId);
        Assert.Equal(HttpStatusCode.Created, (await http.SendRecipeAsync(Recipe("Soup"), recipeId)).StatusCode); // Renames it.

        var meal = (await ListAsync(http))[0];
        Assert.Equal(("Soup", recipeId, "soup"), (meal.Name, meal.Recipe!.Id, meal.Recipe.Slug));

        Assert.Equal(HttpStatusCode.NoContent,
            (await http.DeleteAsync($"{NewRecipes.Address}/{recipeId}", TestContext.Current.CancellationToken)).StatusCode);
        var meals = await ListAsync(http);
        Assert.Equal(("Soup", null), (meals[0].Name, meals[0].Recipe));
        Assert.Equal(("Cake", otherId), (meals[1].Name, meals[1].Recipe!.Id));
    }

    [Fact]
    public async Task A_meal_can_become_a_recipe_and_something_else_again()
    {
        var http = app.SignedIn();
        var recipeId = await AddRecipeAsync(http, "Soup");
        var id = await AddAsync(http, "Leftovers");
        Assert.Equal(HttpStatusCode.OK, (await EditAsync(http, id, "Soup", recipeId: recipeId)).StatusCode);
        Assert.Equal(recipeId, Assert.Single(await ListAsync(http)).Recipe!.Id);
        Assert.Equal(HttpStatusCode.OK, (await EditAsync(http, id, "Pizza")).StatusCode);
        var meal = Assert.Single(await ListAsync(http));
        Assert.Equal(("Pizza", null), (meal.Name, meal.Recipe));
    }

    /// <summary>Deleting waits for a rename that isn't finished, so the meal always gets the title that was saved.</summary>
    [Fact]
    public async Task Renaming_and_deleting_a_recipe_at_the_same_moment_keeps_the_last_title()
    {
        var http = app.SignedIn();
        var username = (await (await http.SendRecipeAsync(Recipe("Other"))).Content.ReadFromJsonAsync<SavedRecipe>(TestContext.Current.CancellationToken))!.Username;
        for (var round = 0; round < 10; round++)
        {
            var id = await AddRecipeAsync(http, $"Old {round}");
            var mealId = await AddAsync(http, "Soup", recipeId: id);
            var saved = await http.GetFromJsonAsync<JsonElement>($"{NewRecipes.Address}/{username}/old-{round}", TestContext.Current.CancellationToken);
            var rename = http.PutAsJsonAsync($"{NewRecipes.Address}/{id}",
                new { updatedAtUtc = saved.GetProperty("updatedAtUtc"), recipe = Recipe($"New {round}") }, TestContext.Current.CancellationToken);
            var delete = http.DeleteAsync($"{NewRecipes.Address}/{id}", TestContext.Current.CancellationToken);
            var isRenamed = (await rename).IsSuccessStatusCode;
            Assert.Equal(HttpStatusCode.NoContent, (await delete).StatusCode);
            var meal = await http.GetFromJsonAsync<MealDetails>($"/api/meals/{mealId}", TestContext.Current.CancellationToken);
            Assert.Equal(isRenamed ? $"New {round}" : $"Old {round}", meal!.Name);
        }
    }

    [Fact]
    public async Task Only_own_recipes_can_be_planned()
    {
        var (http, other) = (app.SignedIn(), app.SignedIn());
        var recipeId = await AddRecipeAsync(other, "Secret sauce");
        await RefusesAsync("recipe has been deleted", await SendAsync(http, "Mine", recipeId: recipeId));
        await RefusesAsync("recipe has been deleted", await SendAsync(http, "Mine", recipeId: Guid.CreateVersion7()));
        var id = await AddAsync(http, "Mine");
        await RefusesAsync("recipe has been deleted", await EditAsync(http, id, "Mine", recipeId: recipeId));
        Assert.Null(Assert.Single(await ListAsync(http)).Recipe);
    }

    [Fact]
    public async Task Adding_a_meal_again_replaces_it()
    {
        var http = app.SignedIn();
        var id = Guid.CreateVersion7();
        var answers = await Task.WhenAll(SendAsync(http, "Suop", id: id), SendAsync(http, "Suop", id: id));
        Assert.All(answers, answer => Assert.Equal(HttpStatusCode.Created, answer.StatusCode));
        Assert.Equal(HttpStatusCode.Created, (await SendAsync(http, "Soup", id: id)).StatusCode);
        Assert.Equal("Soup", Assert.Single(await ListAsync(http)).Name);
    }

    [Fact]
    public async Task Other_people_cannot_see_or_change_a_meal()
    {
        var (owner, other) = (app.SignedIn(), app.SignedIn());
        var id = await AddAsync(owner, "Soup");
        Assert.Empty(await ListAsync(other));
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"{Address}/{id}", TestContext.Current.CancellationToken)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await EditAsync(other, id, "Mine")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.DeleteAsync($"{Address}/{id}", TestContext.Current.CancellationToken)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await SendAsync(other, "Mine", id: id)).StatusCode);
        Assert.Equal("Soup", Assert.Single(await ListAsync(owner)).Name);
    }

    [Fact]
    public async Task Two_people_cannot_add_a_meal_with_the_same_ID_at_the_same_moment()
    {
        var id = Guid.CreateVersion7();
        var answers = await Task.WhenAll(SendAsync(app.SignedIn(), "Soup", id: id), SendAsync(app.SignedIn(), "Soup", id: id));
        Assert.Equal([HttpStatusCode.Created, HttpStatusCode.Conflict], answers.Select(answer => answer.StatusCode).Order());
    }

    [Fact]
    public async Task Someone_who_is_not_signed_in_gets_no_meals()
    {
        var http = app.SignedOut();
        Assert.Equal(HttpStatusCode.Unauthorized, (await http.GetAsync($"{Address}?from={Today:O}", TestContext.Current.CancellationToken)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await http.GetAsync($"{Address}/{Guid.Empty}", TestContext.Current.CancellationToken)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await SendAsync(http, "Soup")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await EditAsync(http, Guid.Empty, "Soup")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await http.DeleteAsync($"{Address}/{Guid.Empty}", TestContext.Current.CancellationToken)).StatusCode);
    }

    /// <summary>The day before and after are still today somewhere in the world, so the limits are a day wider than on the page.</summary>
    [Fact]
    public async Task Meals_can_be_planned_from_today_until_the_end_of_next_week()
    {
        const string reason = "until the end of next week";
        var http = app.SignedIn();
        await AddAsync(http, "First", date: Today.AddDays(-1));
        await AddAsync(http, "Last", date: MondayOf(Today).AddDays(13));
        await RefusesAsync(reason, await SendAsync(http, "Too early", date: Today.AddDays(-2)));
        await RefusesAsync(reason, await SendAsync(http, "Too late", date: MondayOf(Today.AddDays(1)).AddDays(14)));
    }

    [Theory]
    [InlineData("""{ "name": null }""")]
    [InlineData("""{ "name": "  " }""")]
    [InlineData("""{ "name": "Soup", "time": "25:00" }""")]
    [InlineData("""{ "name": "Soup", "time": "" }""")]
    [InlineData("null")]
    public async Task Invalid_meals_are_not_saved(string meal)
    {
        var http = app.SignedIn();
        using var added = Json($$"""{ "id": "{{Guid.CreateVersion7()}}", "date": "{{Today:O}}", "meal": {{meal}} }""");
        Assert.Equal(HttpStatusCode.BadRequest, (await http.PostAsync(Address, added, TestContext.Current.CancellationToken)).StatusCode);

        var id = await AddAsync(http, "Stew");
        using var changed = Json(meal);
        Assert.Equal(HttpStatusCode.BadRequest, (await http.PutAsync($"{Address}/{id}", changed, TestContext.Current.CancellationToken)).StatusCode);
        Assert.Equal("Stew", Assert.Single(await ListAsync(http)).Name);

        static StringContent Json(string json) => new(json, Encoding.UTF8, "application/json");
    }

    [Fact]
    public async Task A_name_has_at_most_200_characters()
    {
        var http = app.SignedIn();
        await AddAsync(http, new string('a', 200));
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(http, new string('a', 201))).StatusCode);
    }

    [Fact]
    public async Task Other_sites_cannot_send_a_meal_with_a_form()
    {
        var http = app.SignedIn();
        var json = JsonSerializer.Serialize(new { id = Guid.CreateVersion7(), date = Today, meal = new { name = "Soup" } });
        using var content = new StringContent(json, Encoding.UTF8, "text/plain");
        Assert.False((await http.PostAsync(Address, content, TestContext.Current.CancellationToken)).IsSuccessStatusCode);
        Assert.Empty(await ListAsync(http));
    }
}
