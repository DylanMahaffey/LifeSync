using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace EndToEnd.Tests;

public class RecipesTests(Apps apps)
{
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
    public async Task The_landing_page_fits_a_phone_screen()
    {
        var page = await apps.NewPageAsync(phone: true);
        await page.GotoAsync(apps.RecipesUrl);
        await Expect(page.GetByRole(AriaRole.Heading)).ToBeVisibleAsync();
        await Apps.FitsPhoneAsync(page);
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
