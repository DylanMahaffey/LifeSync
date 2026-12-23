using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace EndToEnd.Tests;

public class SignInTests(Apps apps) : IClassFixture<Apps>
{
    private const string Password = "correct horse battery";

    private static ILocator Button(IPage page, string name) => page.GetByRole(AriaRole.Button, new() { Name = name });
    private static ILocator Link(IPage page, string name) => page.GetByRole(AriaRole.Link, new() { Name = name });
    private static ILocator Heading(IPage page, string name) => page.GetByRole(AriaRole.Heading, new() { Name = name });

    private async Task<string> RegisterAsync(IPage page)
    {
        var email = $"{Guid.NewGuid():N}@example.test";
        await page.GotoAsync($"{apps.LoginUrl}/account/register");
        await page.GetByLabel("Name").FillAsync("Ada Lovelace");
        await page.GetByLabel("Email").FillAsync(email);
        await page.GetByLabel("Password").FillAsync(Password);
        await Button(page, "Create account").ClickAsync();
        await Expect(Heading(page, "Check your email")).ToBeVisibleAsync();

        await page.GotoAsync(await apps.Mailbox.WaitForLinkAsync(email, "Confirm your email"));
        await page.GetByLabel("Password").FillAsync(Password);
        await Button(page, "Confirm email").ClickAsync();
        await Expect(page.GetByRole(AriaRole.Status)).ToContainTextAsync("Your email is confirmed");
        return email;
    }

    private async Task SignInFromSampleAppAsync(IPage page, string email, string password = Password)
    {
        await page.GotoAsync(apps.SampleUrl);
        await Link(page, "Sign in").ClickAsync();
        await page.GetByLabel("Email").FillAsync(email);
        await page.GetByLabel("Password").FillAsync(password);
        await Button(page, "Sign in").ClickAsync();
    }

    [Fact]
    public async Task A_new_user_can_register_sign_in_to_an_app_and_sign_out()
    {
        var page = await apps.NewPageAsync();
        var email = await RegisterAsync(page);

        await SignInFromSampleAppAsync(page, email);
        await Expect(page).ToHaveURLAsync($"{apps.SampleUrl}/me");
        await Expect(page.GetByText(email)).ToBeVisibleAsync();
        await Expect(page.GetByText("Ada Lovelace")).ToBeVisibleAsync();

        await Link(page, "Home").ClickAsync();
        await Button(page, "Sign out").ClickAsync();
        await Expect(page.GetByText("You're not signed in.")).ToBeVisibleAsync();

        // Signing out of the app also ended the central session.
        await page.GotoAsync($"{apps.LoginUrl}/account/profile");
        await Expect(Heading(page, "Sign in")).ToBeVisibleAsync();
    }

    [Fact]
    public async Task Someone_already_signed_in_enters_an_app_without_a_password()
    {
        var page = await apps.NewPageAsync();
        var email = await RegisterAsync(page);
        await page.GetByLabel("Email").FillAsync(email);
        await page.GetByLabel("Password").FillAsync(Password);
        await Button(page, "Sign in").ClickAsync();
        await Expect(Heading(page, "Your profile")).ToBeVisibleAsync();

        await page.GotoAsync(apps.SampleUrl);
        await Link(page, "Sign in").ClickAsync();
        await Expect(page).ToHaveURLAsync($"{apps.SampleUrl}/me");
    }

    [Fact]
    public async Task The_sample_app_fits_a_phone_screen()
    {
        var page = await apps.NewPageAsync(phone: true);
        var email = await RegisterAsync(page);
        await page.GotoAsync(apps.SampleUrl);
        await FitsPhoneAsync(page);

        await SignInFromSampleAppAsync(page, email);
        await Expect(page).ToHaveURLAsync($"{apps.SampleUrl}/me");
        await FitsPhoneAsync(page);
    }

    // Without a viewport setting, or with content that is too wide, phones zoom out and the text becomes tiny.
    private static async Task FitsPhoneAsync(IPage page) =>
        Assert.Equal(Apps.PhoneWidth, await page.EvaluateAsync<int>("window.innerWidth"));

    [Fact]
    public async Task A_wrong_password_does_not_sign_in()
    {
        var page = await apps.NewPageAsync();
        var email = await RegisterAsync(page);
        await SignInFromSampleAppAsync(page, email, "not the password");
        await Expect(page.GetByText("That email and password don't match")).ToBeVisibleAsync();
        await page.GotoAsync(apps.SampleUrl);
        await Expect(page.GetByText("You're not signed in.")).ToBeVisibleAsync();
    }

    [Fact]
    public async Task A_recovery_code_completes_two_step_sign_in()
    {
        var page = await apps.NewPageAsync();
        var email = await RegisterAsync(page);
        await page.GetByLabel("Email").FillAsync(email);
        await page.GetByLabel("Password").FillAsync(Password);
        await Button(page, "Sign in").ClickAsync();
        await Link(page, "Authenticator app").ClickAsync();
        // The image only has a width if the page's content security policy allowed it to load.
        Assert.True(await page.GetByAltText("QR code").EvaluateAsync<int>("image => image.naturalWidth") > 0);

        var key = await page.Locator("#authenticator-key").InnerTextAsync();
        await page.GetByLabel("6-digit code").FillAsync(LoginServer.Tests.Totp.Code(key));
        await page.GetByLabel("Current password").FillAsync(Password);
        await Button(page, "Turn on two-step sign-in").ClickAsync();
        var recoveryCode = await page.Locator("#recovery-codes code").First.InnerTextAsync();

        var otherDevice = await apps.NewPageAsync();
        await SignInFromSampleAppAsync(otherDevice, email);
        await otherDevice.GetByLabel("Authenticator or recovery code").FillAsync(recoveryCode);
        await Button(otherDevice, "Continue").ClickAsync();
        await Expect(otherDevice).ToHaveURLAsync($"{apps.SampleUrl}/me");
    }

    [Fact]
    public async Task A_forgotten_password_can_be_replaced()
    {
        const string newPassword = "a different long phrase";
        var page = await apps.NewPageAsync();
        var email = await RegisterAsync(page);
        await Link(page, "Forgot your password?").ClickAsync();
        await page.GetByLabel("Email").FillAsync(email);
        await Button(page, "Email me a link").ClickAsync();
        await page.GotoAsync(await apps.Mailbox.WaitForLinkAsync(email, "Reset your password"));
        await page.GetByLabel("New password").FillAsync(newPassword);
        await Button(page, "Change password").ClickAsync();

        await SignInFromSampleAppAsync(page, email, newPassword);
        await Expect(page).ToHaveURLAsync($"{apps.SampleUrl}/me");
    }
}
