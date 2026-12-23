using System.ComponentModel.DataAnnotations;
using LoginServer.Accounts;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace LoginServer.Pages.Account;

public class LoginModel(
    LoginSignInManager signIn, AccountSecurity security, AccountEmails emails, SourceApp source,
    ILogger<LoginModel> logger) : PageModel
{
    [BindProperty(SupportsGet = true)]
    public string? ReturnUrl { get; set; }

    [BindProperty, Required, EmailAddress, StringLength(256)]
    public string Email { get; set; } = "";

    [BindProperty, Required, StringLength(128), DataType(DataType.Password)]
    public string Password { get; set; } = "";

    [BindProperty, Display(Name = "Keep me signed in")]
    public bool RememberMe { get; set; }

    /// <summary>The ID of the app this person came from.</summary>
    public string? App => source.FromReturnUrl(ReturnUrl);

    public void OnGet() => ModelState.Clear();

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid)
        {
            return Page();
        }

        var user = await signIn.UserManager.FindByEmailAsync(Email.Trim());
        if (user is null)
        {
            security.SpendPasswordCheckTime(Password);
            return Failed();
        }

        var result = await signIn.PasswordSignInAsync(user, Password, RememberMe, lockoutOnFailure: true);
        if (result.Succeeded)
        {
            logger.LogInformation("User {UserId} signed in", user.Id);
            return LocalRedirect(Url.IsLocalUrl(ReturnUrl) ? ReturnUrl : "/");
        }

        if (result.RequiresTwoFactor)
        {
            return RedirectToPage("LoginMfa", new { ReturnUrl, RememberMe });
        }

        if (result.IsNotAllowed && await security.VerifyPasswordAsync(user, Password))
        {
            // Only someone who knows the password learns that the account is waiting for confirmation.
            await emails.SendConfirmationAsync(user, App);
            return RedirectToPage("CheckEmail", new { App });
        }

        if (result.IsLockedOut)
        {
            security.SpendPasswordCheckTime(Password);
            logger.LogWarning("Sign-in refused for locked user {UserId}", user.Id);
        }

        return Failed();
    }

    // One message for every failure, so it doesn't reveal which emails are registered.
    private PageResult Failed()
    {
        ModelState.AddModelError("",
            "That email and password don't match, or there were too many attempts. Try again in 15 minutes, or reset your password.");
        return Page();
    }
}
