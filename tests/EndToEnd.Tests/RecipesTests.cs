using System.Text.RegularExpressions;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace EndToEnd.Tests;

public class RecipesTests(Apps apps)
{
    private static ILocator Link(IPage page, string name) => page.GetByRole(AriaRole.Link, new() { Name = name });
    private static ILocator Dashboard(IPage page) => page.GetByRole(AriaRole.Heading, new() { Name = "Your recipes" });

    /// <summary>The address of someone's dashboard.</summary>
    private static readonly Regex OwnRecipes = new("/recipes/ada-[0-9a-f]+$");

    /// <summary>A new person on their dashboard.</summary>
    private async Task<IPage> SignedInAsync(bool phone = false)
    {
        var page = await apps.NewPageAsync(phone);
        var email = await apps.RegisterAsync(page);
        await page.GotoAsync($"{apps.RecipesUrl}/sign-in");
        await Apps.SignInAsync(page, email);
        await Expect(Dashboard(page)).ToBeVisibleAsync();
        return page;
    }

    private static async Task PretendSignedInAsync(IPage page, string name)
    {
        await page.RouteAsync("**/api/me", route => route.FulfillAsync(new() { Json = new { name, username = "ada" } }));
        await page.RouteAsync("**/api/recipes/ada", route => route.FulfillAsync(new() { Json = Array.Empty<object>() }));
    }

    [Fact]
    public async Task The_landing_page_opens_without_signing_in()
    {
        var page = await apps.NewPageAsync();
        var errors = new List<string>();
        page.Console += (_, message) =>
        {
            if (message.Type == "error") errors.Add(message.Text);
        };
        page.PageError += (_, error) => errors.Add(error);

        await page.GotoAsync(apps.RecipesUrl);
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "LifeSync Recipes" })).ToBeVisibleAsync();
        await Expect(page).ToHaveURLAsync($"{apps.RecipesUrl}/");
        Assert.Empty(errors);
    }

    [Fact]
    public async Task The_pages_fit_a_phone_screen()
    {
        var page = await apps.NewPageAsync(phone: true);
        var email = await apps.RegisterAsync(page);
        await page.GotoAsync(apps.RecipesUrl);
        await Expect(page.GetByRole(AriaRole.Heading)).ToBeVisibleAsync();
        await Apps.FitsPhoneAsync(page);

        await Link(page, "Sign in").ClickAsync();
        await Apps.SignInAsync(page, email);
        await Expect(Dashboard(page)).ToBeVisibleAsync();
        await Apps.FitsPhoneAsync(page);
    }

    [Fact]
    public async Task A_very_long_name_fits_a_phone_screen()
    {
        var page = await apps.NewPageAsync(phone: true);
        await PretendSignedInAsync(page, new string('W', 100));
        await page.GotoAsync(apps.RecipesUrl);
        await Expect(page.GetByText("WWW")).ToBeVisibleAsync();
        await Apps.FitsPhoneAsync(page);
    }

    [Fact]
    public async Task Someone_can_sign_in_and_out()
    {
        var page = await apps.NewPageAsync();
        var email = await apps.RegisterAsync(page);
        await page.GotoAsync(apps.RecipesUrl);
        await Link(page, "Sign in").ClickAsync();
        await Apps.SignInAsync(page, email);
        await Expect(page).ToHaveURLAsync(OwnRecipes);
        await Expect(Dashboard(page)).ToBeVisibleAsync();
        await page.ReloadAsync();
        await Expect(Dashboard(page)).ToBeVisibleAsync();

        await page.GetByRole(AriaRole.Button, new() { Name = "Sign out" }).ClickAsync();
        await Expect(Link(page, "Sign in")).ToBeVisibleAsync();
        await Expect(page).ToHaveURLAsync($"{apps.RecipesUrl}/");

        // Signing out also ended the central session, so signing in asks for the password again.
        await Link(page, "Sign in").ClickAsync();
        await Expect(page.GetByLabel("Password")).ToBeVisibleAsync();
    }

    [Fact]
    public async Task Someone_signed_in_to_another_app_enters_without_a_password()
    {
        var page = await apps.NewPageAsync();
        var email = await apps.RegisterAsync(page);
        await page.GotoAsync($"{apps.SampleUrl}/me");
        await Apps.SignInAsync(page, email);
        await Expect(page).ToHaveURLAsync($"{apps.SampleUrl}/me");

        await page.GotoAsync(apps.RecipesUrl);
        await Link(page, "Sign in").ClickAsync();
        await Expect(Dashboard(page)).ToBeVisibleAsync();
    }

    [Fact]
    public async Task Someone_who_creates_an_account_comes_back_to_the_app()
    {
        var page = await apps.NewPageAsync();
        await page.GotoAsync(apps.RecipesUrl);
        await Link(page, "Create an account").ClickAsync();
        var email = await apps.FillInRegistrationAsync(page);
        await Apps.SignInAsync(page, email);
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Choose a username" })).ToBeVisibleAsync();
        await page.GetByLabel("Username").FillAsync(Apps.NewUsername());
        await page.Keyboard.PressAsync("Enter");
        await Expect(page).ToHaveURLAsync(OwnRecipes);
        await Expect(Dashboard(page)).ToBeVisibleAsync();
    }

    [Fact]
    public async Task Someone_who_resets_their_password_comes_back_to_the_app()
    {
        const string newPassword = "a different long phrase";
        var page = await apps.NewPageAsync();
        var email = await apps.RegisterAsync(page);
        await page.GotoAsync(apps.RecipesUrl);
        await Link(page, "Sign in").ClickAsync();
        await Link(page, "Forgot your password?").ClickAsync();
        await page.GetByLabel("Email").FillAsync(email);
        await page.GetByRole(AriaRole.Button, new() { Name = "Email me a link" }).ClickAsync();
        await page.GotoAsync(await apps.Mailbox.WaitForLinkAsync(email, "Reset your password"));
        await page.GetByLabel("New password").FillAsync(newPassword);
        await page.GetByRole(AriaRole.Button, new() { Name = "Change password" }).ClickAsync();
        await Expect(page.GetByRole(AriaRole.Status)).ToContainTextAsync("Your password is changed");
        await Apps.SignInAsync(page, email, newPassword);
        await Expect(page).ToHaveURLAsync(OwnRecipes);
        await Expect(Dashboard(page)).ToBeVisibleAsync();
    }

    [Fact]
    public async Task A_sign_in_that_fails_leads_back_to_the_landing_page()
    {
        var page = await apps.NewPageAsync();
        await page.GotoAsync($"{apps.RecipesUrl}/signin-oidc?code=made-up&state=made-up");
        await Expect(page).ToHaveURLAsync($"{apps.RecipesUrl}/");
        await Expect(Link(page, "Sign in")).ToBeVisibleAsync();
    }

    [Fact]
    public async Task Signing_in_leaves_nothing_that_scripts_can_read()
    {
        var page = await SignedInAsync();
        Assert.Equal("", await page.EvaluateAsync<string>("document.cookie"));
        Assert.Equal(0, await page.EvaluateAsync<int>("localStorage.length + sessionStorage.length"));

        var me = await page.APIRequest.GetAsync($"{apps.RecipesUrl}/api/me");
        Assert.Equal("no-store", me.Headers["cache-control"]);
        Assert.StartsWith("{\"name\":\"Ada Lovelace\",\"username\":\"ada-", await me.TextAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Someone_can_add_a_recipe_with_the_keyboard()
    {
        var page = await SignedInAsync();
        await Link(page, "Add a recipe").PressAsync("Enter");
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Add a recipe" })).ToBeFocusedAsync();

        await TabAndTypeAsync("Pancakes");
        await page.Keyboard.PressAsync("Tab");
        await page.Keyboard.PressAsync("Enter"); // Add a description, which moves to its field.
        await page.Keyboard.TypeAsync("For a slow morning");
        await TabAndTypeAsync("americ"); // Tags
        await page.Keyboard.PressAsync("ArrowDown");
        await page.Keyboard.PressAsync("ArrowDown");
        await page.Keyboard.PressAsync("Enter"); // The second suggestion, after "American".
        await page.Keyboard.TypeAsync("Slow morning");
        await page.Keyboard.PressAsync("Enter");
        await page.Keyboard.PressAsync("Tab"); // Remove Latin American
        await page.Keyboard.PressAsync("Tab"); // Remove Slow morning
        await TabAndTypeAsync("4");
        await page.Keyboard.PressAsync("Tab"); // Add macros
        await TabAndTypeAsync("1 1/2");
        await TabAndTypeAsync("cup");
        await TabAndTypeAsync("flour");
        await page.Keyboard.PressAsync("Tab"); // More options
        await page.Keyboard.PressAsync("Tab"); // Remove
        await page.Keyboard.PressAsync("Tab");
        await page.Keyboard.PressAsync("Enter"); // Add an ingredient, which moves to its amount.
        await page.Keyboard.PressAsync("Tab"); // Unit
        await page.Keyboard.PressAsync("Tab"); // Name
        await page.Keyboard.PressAsync("Tab");
        await page.Keyboard.PressAsync("Enter"); // More options, which moves to the amount type.
        await page.Keyboard.TypeAsync("Describe");
        await TabAndTypeAsync("a handful");
        await TabAndTypeAsync("berries");
        await page.Keyboard.PressAsync("Tab");
        await page.Keyboard.PressAsync("Space"); // Optional
        await page.Keyboard.PressAsync("Tab"); // Remove
        await page.Keyboard.PressAsync("Tab");
        await TabAndTypeAsync("Mix, then fry.");
        await page.Keyboard.PressAsync("Tab");
        await page.Keyboard.PressAsync("Tab");
        await page.Keyboard.PressAsync("Tab");
        await page.Keyboard.PressAsync("Enter"); // Save recipe

        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Pancakes" })).ToBeFocusedAsync();
        await page.ReloadAsync();
        await Expect(page.GetByText("Latin American · Slow morning")).ToBeVisibleAsync();
        await Expect(page.GetByText("Serves 4")).ToBeVisibleAsync();
        await Expect(page.GetByRole(AriaRole.Listitem)).ToHaveTextAsync(["1 1/2 cups flour", "berries, a handful (optional)", "Mix, then fry."]);

        await page.GoBackAsync(); // Not to an empty form.
        await Expect(Dashboard(page)).ToBeVisibleAsync();
        await Link(page, "Pancakes").ClickAsync();
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Pancakes" })).ToBeVisibleAsync();

        async Task TabAndTypeAsync(string text)
        {
            await page.Keyboard.PressAsync("Tab");
            await page.Keyboard.TypeAsync(text);
        }
    }

    [Fact]
    public async Task Someone_can_edit_a_recipe_with_the_keyboard()
    {
        var page = await SignedInAsync();
        await Apps.AddRecipeAsync(page, "Soup");
        await Link(page, "Edit recipe").PressAsync("Enter");
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Edit Soup" })).ToBeFocusedAsync();

        await page.Keyboard.PressAsync("Tab");
        await page.Keyboard.TypeAsync("Stew"); // Tabbing to a field selects what is in it.
        await page.Keyboard.PressAsync("Enter");

        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Stew" })).ToBeFocusedAsync();
        await page.ReloadAsync();
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Stew" })).ToBeVisibleAsync();
        await Expect(page.GetByRole(AriaRole.Listitem)).ToHaveTextAsync(["Tomatoes", "Simmer."]);
    }

    [Fact]
    public async Task Someone_can_search_their_recipes_with_the_keyboard()
    {
        var page = await SignedInAsync(phone: true);
        await Apps.AddRecipeAsync(page, "Soup");
        await Link(page, "Back to your recipes").ClickAsync();
        await Apps.AddRecipeAsync(page, "Stew", "Shrimp");
        await Link(page, "Back to your recipes").ClickAsync();
        await Expect(page.GetByRole(AriaRole.Listitem)).ToHaveCountAsync(2);
        await Apps.FitsPhoneAsync(page);

        await page.GetByLabel("Title").FocusAsync();
        await page.Keyboard.PressAsync("Tab");
        await page.Keyboard.TypeAsync("shrimp");
        await page.Keyboard.PressAsync("Enter");
        await Expect(page.GetByRole(AriaRole.Status)).ToHaveTextAsync("Showing 1 of 2 recipes");
        await Expect(page.GetByLabel("Ingredient")).ToBeFocusedAsync();
        await Expect(Link(page, "Soup")).ToHaveCountAsync(0);
        await page.ReloadAsync();
        await Expect(page.GetByRole(AriaRole.Status)).ToHaveTextAsync("Showing 1 of 2 recipes");

        await Link(page, "Stew").PressAsync("Enter");
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Stew" })).ToBeFocusedAsync();
        await page.GoBackAsync();
        await Expect(page.GetByRole(AriaRole.Status)).ToHaveTextAsync("Showing 1 of 2 recipes");
        await Expect(page.GetByLabel("Ingredient")).ToHaveValueAsync("shrimp");

        var clear = page.GetByRole(AriaRole.Button, new() { Name = "Clear" });
        await clear.PressAsync("Enter");
        await Expect(page.GetByRole(AriaRole.Status)).ToHaveTextAsync("2 recipes");
        await Expect(clear).ToBeFocusedAsync();
    }

    [Fact]
    public async Task Someone_can_scale_a_recipe_with_the_keyboard()
    {
        var page = await SignedInAsync(phone: true);
        await Apps.AddRecipeAsync(page, "Soup", "tomatoes", amount: "3", servings: "4");
        var ingredient = page.GetByRole(AriaRole.Listitem).First;
        var status = page.GetByRole(AriaRole.Status);
        await page.GetByRole(AriaRole.Button, new() { Name = "Scale this recipe" }).PressAsync("Enter");
        await Expect(page.GetByLabel("Scale by")).ToBeFocusedAsync();
        await Expect(status).ToHaveTextAsync("Showing the amounts as saved.");
        await Apps.FitsPhoneAsync(page);

        await page.Keyboard.PressAsync("Tab");
        await page.Keyboard.TypeAsync("6"); // Tabbing to a field selects what is in it.
        await page.Keyboard.PressAsync("Enter");
        await Expect(status).ToHaveTextAsync("Showing amounts for 6 people.");
        await Expect(ingredient).ToHaveTextAsync("4 1/2 tomatoes");
        await Expect(page.GetByLabel("How many people")).ToBeFocusedAsync();
        await page.ReloadAsync();
        await Expect(ingredient).ToHaveTextAsync("4 1/2 tomatoes");

        await page.GetByLabel("Scale by").FocusAsync();
        await page.Keyboard.TypeAsync("3 tom");
        await page.Keyboard.PressAsync("Tab");
        await page.Keyboard.TypeAsync("9");
        await page.Keyboard.PressAsync("Enter");
        await Expect(status).ToHaveTextAsync("Showing amounts for 9 tomatoes, enough for 12 people.");
        await page.GoBackAsync();
        await Expect(page.GetByLabel("How many people")).ToHaveValueAsync("6");

        var reset = page.GetByRole(AriaRole.Button, new() { Name = "Reset" });
        await reset.PressAsync("Enter");
        await Expect(ingredient).ToHaveTextAsync("3 tomatoes");
        await Expect(reset).ToBeFocusedAsync();
        await Link(page, "Edit recipe").ClickAsync(); // Scaling never changes the recipe.
        await Expect(page.GetByLabel("Servings")).ToHaveValueAsync("4");
    }

    [Fact]
    public async Task Someone_can_add_and_remove_macros_with_the_keyboard()
    {
        var page = await SignedInAsync(phone: true);
        await Apps.AddRecipeAsync(page, "Soup", servings: "4");
        await Expect(page.GetByText("Macros")).ToHaveCountAsync(0);
        await Link(page, "Edit recipe").ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Add macros" }).PressAsync("Enter");
        await Expect(page.GetByLabel("Where they come from")).ToBeFocusedAsync();
        await page.Keyboard.TypeAsync("Type them in");
        await page.Keyboard.PressAsync("Tab");
        await Expect(page.GetByLabel("Calories")).ToBeFocusedAsync();
        foreach (var amount in new[] { "320", "12.5", "40", "0" })
        {
            await page.Keyboard.TypeAsync(amount);
            await page.Keyboard.PressAsync("Tab");
        }

        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Remove macros" })).ToBeFocusedAsync();
        await Apps.FitsPhoneAsync(page);
        await page.GetByLabel("Calories").PressAsync("Enter");
        await Expect(page.GetByRole(AriaRole.Listitem).Filter(new() { HasText = "Protein: 12.5 g" })).ToBeVisibleAsync();

        await Link(page, "Edit recipe").ClickAsync();
        await Expect(page.GetByLabel("Carbs (g)")).ToHaveValueAsync("40");
        await page.GetByRole(AriaRole.Button, new() { Name = "Remove macros" }).PressAsync("Enter");
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Add macros" })).ToBeFocusedAsync();
        await page.GetByLabel("Servings").PressAsync("Enter");
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Soup", Exact = true })).ToBeVisibleAsync();
        await Expect(page.GetByText("Macros")).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task Someone_can_calculate_macros_with_the_keyboard()
    {
        var page = await SignedInAsync(phone: true);
        await Apps.AddRecipeAsync(page, "Garlic soup", ingredient: "garlic", amount: "2", servings: "2");
        await Link(page, "Edit recipe").ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Add macros" }).PressAsync("Enter");
        await page.GetByLabel("Unit").FocusAsync();
        await page.Keyboard.TypeAsync("clove");
        await PickFoodAsync(1, "Garlic, raw");
        await page.Keyboard.PressAsync("Tab");
        await Expect(page.GetByLabel("Total weight (g)")).ToBeFocusedAsync();
        await Expect(page.GetByLabel("Total weight (g)")).ToHaveValueAsync("6");
        await page.Keyboard.TypeAsync("200"); // Replaces what was filled in, because Tab selects it.
        await Apps.FitsPhoneAsync(page);

        await page.GetByRole(AriaRole.Button, new() { Name = "Add an ingredient" }).PressAsync("Enter");
        await page.Keyboard.TypeAsync("1");
        await page.GetByRole(AriaRole.Button, new() { Name = "More options for ingredient 2" }).PressAsync("Enter");
        await page.GetByLabel("Optional", new() { Exact = true }).PressAsync("Space");
        await Ingredient(2).GetByLabel("Name").FillAsync("onions");
        await PickFoodAsync(2, "Onions, raw");
        await Expect(Ingredient(2).GetByText("large: 150 g")).ToBeVisibleAsync();
        await Apps.FitsPhoneAsync(page);
        await Ingredient(2).GetByLabel("Total weight (g)").FillAsync("150");
        await page.Keyboard.PressAsync("Enter");

        // 200 grams of garlic have 298 calories, and 150 grams of onion have 60.
        await Expect(page.GetByText("Calories: 149", new() { Exact = true })).ToBeVisibleAsync();
        await Expect(page.GetByRole(AriaRole.Listitem).Filter(new() { HasText = "with onions: 179 calories" })).ToBeVisibleAsync();
        await Apps.FitsPhoneAsync(page);

        ILocator Ingredient(int number) => page.GetByRole(AriaRole.Group, new() { Name = $"Ingredient {number}" });

        async Task PickFoodAsync(int number, string food)
        {
            await Ingredient(number).GetByRole(AriaRole.Combobox, new() { NameRegex = new("^Food") }).PressAsync("ArrowDown");
            await Expect(page.GetByRole(AriaRole.Option, new() { Name = food, Exact = true })).ToBeVisibleAsync();
            await page.Keyboard.PressAsync("ArrowDown");
            await page.Keyboard.PressAsync("Enter");
            await Expect(Ingredient(number).GetByRole(AriaRole.Combobox, new() { NameRegex = new("^Food") })).ToHaveValueAsync(food);
        }
    }

    [Fact]
    public async Task Someone_can_use_a_recipe_as_an_ingredient_with_the_keyboard()
    {
        var page = await SignedInAsync(phone: true);
        await Apps.AddRecipeAsync(page, "Pizza dough", ingredient: "flour");
        await Link(page, "Back to your recipes").ClickAsync();
        await Apps.AddRecipeAsync(page, "Pizza", ingredient: "Pizza dough", amount: "1/2", servings: "2");
        await Expect(Link(page, "Pizza dough")).ToHaveCountAsync(0); // Typing the name doesn't link.

        await Link(page, "Edit recipe").PressAsync("Enter");
        var name = page.GetByLabel("Name");
        await name.FillAsync("dough");
        await page.Keyboard.PressAsync("ArrowDown");
        await page.Keyboard.PressAsync("ArrowDown");
        await Expect(page.GetByRole(AriaRole.Option, new() { Name = "Pizza dough (your recipe)", Selected = true })).ToBeVisibleAsync();
        await page.Keyboard.PressAsync("Enter");
        await Expect(page.GetByText("Links to your recipe Pizza dough")).ToBeVisibleAsync();
        await Apps.FitsPhoneAsync(page);
        await page.Keyboard.PressAsync("Tab");
        await page.Keyboard.PressAsync("Enter"); // Remove link, which moves to the name.
        await Expect(name).ToBeFocusedAsync();
        await Expect(page.GetByText("Links to")).ToHaveCountAsync(0);

        await page.Keyboard.TypeAsync(" "); // Suggests again.
        await page.Keyboard.PressAsync("ArrowUp");
        await page.Keyboard.PressAsync("Enter");
        await page.Keyboard.PressAsync("Enter"); // Saves.
        await Expect(page.GetByRole(AriaRole.Listitem).First).ToHaveTextAsync("1/2 Pizza dough");
        await Apps.FitsPhoneAsync(page);
        var pizzaUrl = page.Url;
        await Link(page, "Pizza dough").PressAsync("Enter");
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Pizza dough" })).ToBeFocusedAsync();

        // The dough can't use the pizza that it is in.
        await Link(page, "Edit recipe").PressAsync("Enter");
        await page.GetByLabel("Title").FillAsync("Sourdough");
        await name.FillAsync("pizza");
        await page.Keyboard.PressAsync("ArrowUp");
        await Expect(page.GetByRole(AriaRole.Option, new() { Name = "Pizza dough (your recipe)" })).ToHaveCountAsync(0); // Not itself.
        await page.GetByRole(AriaRole.Option, new() { Name = "Pizza (your recipe)" }).ClickAsync();
        await page.Keyboard.PressAsync("Enter");
        await Expect(page.GetByRole(AriaRole.Alert)).ToHaveTextAsync(
            "The recipe wasn't saved. \"Pizza\" can't be an ingredient, because it already uses this recipe.");
        await Expect(page.GetByRole(AriaRole.Alert)).ToBeFocusedAsync();
        await name.FillAsync("flour");
        await page.GetByRole(AriaRole.Button, new() { Name = "Remove link from ingredient 1" }).PressAsync("Enter");
        await page.Keyboard.PressAsync("Enter");
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Sourdough" })).ToBeFocusedAsync();

        // The pizza keeps the words, also when the dough is gone.
        await page.GotoAsync(pizzaUrl);
        await Link(page, "Pizza dough").PressAsync("Enter");
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Sourdough" })).ToBeFocusedAsync();
        await Link(page, "Delete recipe").PressAsync("Enter");
        await Expect(page.GetByText("1 of your recipes uses it as an ingredient.")).ToBeVisibleAsync();
        await Expect(Link(page, "Pizza")).ToBeVisibleAsync();
        await Apps.FitsPhoneAsync(page);
        await page.GetByRole(AriaRole.Button, new() { Name = "Delete recipe" }).PressAsync("Enter");
        await Expect(Dashboard(page)).ToBeFocusedAsync();
        await Link(page, "Pizza").PressAsync("Enter");
        await Expect(page.GetByRole(AriaRole.Listitem).First).ToHaveTextAsync("1/2 Pizza dough");
        await Expect(Link(page, "Pizza dough")).ToHaveCountAsync(0);
        await Link(page, "Edit recipe").PressAsync("Enter");
        await page.GetByLabel("Title").PressAsync("Enter"); // It can still be saved.
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Pizza", Exact = true })).ToBeFocusedAsync();
    }

    [Fact]
    public async Task Someone_can_count_the_macros_of_a_linked_recipe_with_the_keyboard()
    {
        var page = await SignedInAsync(phone: true);
        await Apps.AddRecipeAsync(page, "Pizza dough", servings: "4");
        var doughUrl = page.Url;
        await Link(page, "Back to your recipes").ClickAsync();
        await Apps.AddRecipeAsync(page, "Pizza", ingredient: "dough", amount: "1/2", servings: "2");
        var pizzaUrl = page.Url;
        await Link(page, "Edit recipe").PressAsync("Enter");
        await page.GetByRole(AriaRole.Button, new() { Name = "Add macros" }).PressAsync("Enter");
        await page.GetByLabel("Name").FillAsync("pizza dough");
        await page.Keyboard.PressAsync("ArrowDown");
        await page.Keyboard.PressAsync("Enter");
        await page.Keyboard.PressAsync("Tab"); // Remove link
        await page.Keyboard.PressAsync("Tab");
        var servings = page.GetByLabel("Servings of Pizza dough");
        await Expect(servings).ToBeFocusedAsync();
        await Expect(servings).ToHaveValueAsync("2");
        await Expect(page.GetByText("That recipe has no macros yet.")).ToBeVisibleAsync();
        await Apps.FitsPhoneAsync(page);
        await page.Keyboard.PressAsync("Enter");
        await Expect(page.GetByText("They can't be calculated, because \"Pizza dough\" has no macros.")).ToBeVisibleAsync();
        await Apps.FitsPhoneAsync(page);

        // The pizza follows the dough.
        await page.GotoAsync($"{doughUrl}/edit");
        await page.GetByRole(AriaRole.Button, new() { Name = "Add macros" }).PressAsync("Enter");
        await page.GetByLabel("Where they come from").SelectOptionAsync("typed");
        foreach (var macro in new[] { "Calories", "Protein (g)", "Carbs (g)", "Fat (g)" })
        {
            await page.GetByLabel(macro).FillAsync("150");
        }

        await page.Keyboard.PressAsync("Enter");
        await Expect(page.GetByText("Calories: 150")).ToBeVisibleAsync();
        await page.GotoAsync(pizzaUrl);
        await Expect(page.GetByText("Calories: 150")).ToBeVisibleAsync(); // 2 servings of the dough, for 2 people.

        await page.GotoAsync($"{doughUrl}/delete");
        await page.GetByRole(AriaRole.Button, new() { Name = "Delete recipe" }).PressAsync("Enter");
        await Expect(Dashboard(page)).ToBeFocusedAsync();
        await page.GotoAsync(pizzaUrl);
        await Expect(page.GetByText("because the recipe for \"Pizza dough\" was deleted.")).ToBeVisibleAsync();
    }

    [Fact]
    public async Task A_shared_link_still_works_after_a_recipe_is_renamed()
    {
        var page = await SignedInAsync();
        await Apps.AddRecipeAsync(page, "Crème brûlée");
        var shared = page.Url;
        Assert.EndsWith("/creme-brulee", shared, StringComparison.Ordinal);

        await Link(page, "Edit recipe").ClickAsync();
        await page.GetByLabel("Title").FillAsync("麻婆豆腐");
        await page.Keyboard.PressAsync("Enter");
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "麻婆豆腐", Exact = true })).ToBeVisibleAsync();
        var renamed = page.Url;
        Assert.EndsWith("/麻婆豆腐", Uri.UnescapeDataString(renamed), StringComparison.Ordinal);

        await page.GotoAsync(shared);
        await Expect(page).ToHaveURLAsync(renamed);
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "麻婆豆腐" })).ToBeVisibleAsync();
    }

    [Fact]
    public async Task An_older_tab_cannot_replace_newer_changes()
    {
        var page = await SignedInAsync();
        await Apps.AddRecipeAsync(page, "Soup");
        var recipeUrl = page.Url;
        var olderTab = await page.Context.NewPageAsync();
        await olderTab.GotoAsync($"{recipeUrl}/edit");
        await olderTab.GetByLabel("Title").FillAsync("Older");

        await Link(page, "Edit recipe").ClickAsync();
        await page.GetByLabel("Title").FillAsync("Newer");
        await page.GetByRole(AriaRole.Button, new() { Name = "Save recipe" }).ClickAsync();
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Newer" })).ToBeVisibleAsync();

        await olderTab.GetByRole(AriaRole.Button, new() { Name = "Save recipe" }).ClickAsync();
        await Expect(olderTab.GetByRole(AriaRole.Alert)).ToContainTextAsync("changed somewhere else");
        await Expect(olderTab.GetByLabel("Title")).ToHaveValueAsync("Older");
        await page.ReloadAsync();
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Newer" })).ToBeVisibleAsync();
    }

    [Fact]
    public async Task Someone_can_delete_a_recipe_with_the_keyboard()
    {
        var page = await SignedInAsync();
        await Apps.AddRecipeAsync(page, "Soup");
        var recipeUrl = page.Url;
        await Link(page, "Delete recipe").PressAsync("Enter");
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Delete Soup?" })).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Tab");
        await page.Keyboard.PressAsync("Enter");

        await Expect(Dashboard(page)).ToBeFocusedAsync();
        await Expect(page.GetByText("You don't have any recipes yet.")).ToBeVisibleAsync();
        await page.GotoAsync(recipeUrl);
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Page not found" })).ToBeVisibleAsync();
    }

    [Fact]
    public async Task Other_people_cannot_open_a_recipe()
    {
        var owner = await SignedInAsync();
        await Apps.AddRecipeAsync(owner, "Secret sauce");

        var other = await SignedInAsync();
        await other.GotoAsync(owner.Url);
        await Expect(other.GetByRole(AriaRole.Heading, new() { Name = "Page not found" })).ToBeVisibleAsync();

        foreach (var page in new[] { "edit", "delete" })
        {
            await other.GotoAsync($"{owner.Url}/{page}");
            await Expect(other.GetByRole(AriaRole.Heading, new() { Name = "Page not found" })).ToBeVisibleAsync();
        }

        var signedOut = await apps.NewPageAsync();
        Assert.Equal(200, (await signedOut.GotoAsync(owner.Url))!.Status);
        await Expect(Link(signedOut, "Sign in")).ToBeVisibleAsync();
        await Expect(signedOut.GetByText("Secret sauce")).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task A_recipe_is_shown_as_text_even_if_it_looks_like_code()
    {
        const string title = "<img src=x onerror=alert(1)>";
        var page = await SignedInAsync();
        await Apps.AddRecipeAsync(page, title);
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = title })).ToBeVisibleAsync();
        await Expect(page.Locator("img")).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task The_recipe_form_fits_a_phone_screen()
    {
        var page = await SignedInAsync(phone: true);
        await page.GotoAsync($"{apps.RecipesUrl}/recipes/new");
        await Expect(page.GetByLabel("Title")).ToBeVisibleAsync();
        await Apps.FitsPhoneAsync(page);
    }

    [Fact]
    public async Task Someone_can_plan_a_recipe_and_something_else_on_a_phone()
    {
        var page = await SignedInAsync(phone: true);
        await Apps.AddRecipeAsync(page, "Tomato soup");
        await page.GotoAsync(apps.RecipesUrl);
        await page.GetByRole(AriaRole.Heading, new() { NameRegex = new("^Plan") }).WaitForAsync(); // Which week it asks for depends on the day.
        await Apps.FitsPhoneAsync(page);
        await page.GotoAsync($"{apps.RecipesUrl}/meals/next");

        await Link(page, "Add a meal on Tuesday").ClickAsync();
        var name = page.GetByLabel("Meal", new() { Exact = true });
        await name.FillAsync("Leftovers");
        await Apps.FitsPhoneAsync(page);
        await page.Keyboard.PressAsync("Enter"); // Sends the form.

        await Link(page, "Add a meal on Tuesday").ClickAsync();
        await name.FillAsync("soup");
        await page.Keyboard.PressAsync("ArrowDown");
        await page.Keyboard.PressAsync("Enter"); // Picks the recipe.
        await Expect(page.GetByText("Links to your recipe")).ToBeVisibleAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Add a time" }).ClickAsync();
        await page.GetByLabel("Time").FillAsync("18:30");
        await page.GetByRole(AriaRole.Button, new() { Name = "Save meal" }).ClickAsync();

        await Expect(page.Locator(".meal .summary")).ToHaveTextAsync([new Regex("^6:30.PM: Tomato soup$"), new Regex("^Leftovers$")]);
        await page.ReloadAsync();
        await Expect(page.Locator(".meal .summary")).ToHaveCountAsync(2);
        await Apps.FitsPhoneAsync(page);
        await page.GetByRole(AriaRole.Link, new() { Name = "Tomato soup", Exact = true }).ClickAsync();
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Tomato soup" })).ToBeVisibleAsync();
    }

    [Theory]
    [InlineData("/no-such-page")]
    [InlineData("/recipes/no/such/page")]
    [InlineData("/no-such-page.html")]
    public async Task Unknown_addresses_show_a_page_with_a_not_found_status(string path)
    {
        var page = await apps.NewPageAsync();
        var response = await page.GotoAsync(apps.RecipesUrl + path);
        Assert.Equal(404, response!.Status);
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Page not found" })).ToBeVisibleAsync();

        await Link(page, "go to the start page").ClickAsync();
        await Expect(page).ToHaveURLAsync($"{apps.RecipesUrl}/");
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "LifeSync Recipes" })).ToBeFocusedAsync();
    }

    [Fact]
    public async Task Unknown_server_addresses_do_not_answer_with_a_page()
    {
        var page = await apps.NewPageAsync();
        var response = await page.APIRequest.GetAsync($"{apps.RecipesUrl}/api/no-such-thing");
        Assert.Equal(404, response.Status);
        Assert.Equal("", await response.TextAsync());
    }

    [Fact]
    public async Task The_keyboard_can_skip_to_the_content()
    {
        var page = await apps.NewPageAsync();
        await PretendSignedInAsync(page, "Ada Lovelace");
        await page.GotoAsync(apps.RecipesUrl);
        await Expect(Dashboard(page)).ToBeVisibleAsync();
        await page.Keyboard.PressAsync("Tab");
        await Expect(Link(page, "Skip to content")).ToBeInViewportAsync();
        await page.Keyboard.PressAsync("Enter");
        await Expect(page).ToHaveURLAsync($"{apps.RecipesUrl}/recipes/ada#content");
    }

    [Fact]
    public async Task Pages_only_run_their_own_scripts_and_cannot_be_framed()
    {
        var page = await apps.NewPageAsync();
        var response = await page.GotoAsync(apps.RecipesUrl);
        var policy = await response!.HeaderValueAsync("content-security-policy");
        Assert.Contains("script-src 'self';", policy, StringComparison.Ordinal);
        Assert.Contains("frame-ancestors 'none'", policy, StringComparison.Ordinal);
    }
}
