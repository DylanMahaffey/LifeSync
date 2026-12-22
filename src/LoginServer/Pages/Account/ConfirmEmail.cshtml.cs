using System.ComponentModel.DataAnnotations;
using LoginServer.Accounts;
using LoginServer.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace LoginServer.Pages.Account;

/// <summary>
/// Asks for the password so that confirming proves the same person registered. Otherwise someone could
/// register a stranger's email with their own password and wait for the stranger to click the link.
/// </summary>
public class ConfirmEmailModel(
    UserManager<ApplicationUser> users, AccountSecurity security, ILogger<ConfirmEmailModel> logger) : PageModel
{
    [BindProperty(SupportsGet = true)]
    public string UserId { get; set; } = "";

    [BindProperty(SupportsGet = true)]
    public string Token { get; set; } = "";

    [BindProperty, Required, StringLength(128), DataType(DataType.Password)]
    public string Password { get; set; } = "";

    public void OnGet() => ModelState.Clear();

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid)
        {
            return Page();
        }

        var user = await users.FindByIdAsync(UserId);
        if (user is null
            || !await security.VerifyPasswordAsync(user, Password)
            || !(await users.ConfirmEmailAsync(user, Token)).Succeeded)
        {
            ModelState.AddModelError("", "The password is wrong, or the link has expired. Sign in to get a new link.");
            return Page();
        }

        logger.LogInformation("User {UserId} confirmed their email", user.Id);
        TempData["Status"] = "Your email is confirmed. You can sign in now.";
        return RedirectToPage("Login");
    }
}
