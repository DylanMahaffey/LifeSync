using System.ComponentModel.DataAnnotations;
using LoginServer.Accounts;
using LoginServer.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace LoginServer.Pages.Account;

public class ResetPasswordModel(
    UserManager<ApplicationUser> users, AccountSecurity security, AccountEmails emails,
    ILogger<ResetPasswordModel> logger) : PageModel
{
    [BindProperty(SupportsGet = true)]
    public string UserId { get; set; } = "";

    [BindProperty(SupportsGet = true)]
    public string Token { get; set; } = "";

    [BindProperty, Required, StringLength(128), DataType(DataType.Password), Display(Name = "New password")]
    public string Password { get; set; } = "";

    public void OnGet() => ModelState.Clear();

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid)
        {
            return Page();
        }

        var user = await users.FindByIdAsync(UserId);
        if (user is null)
        {
            ModelState.AddModelError("", "Invalid token.");
            return Page();
        }

        var result = await users.ResetPasswordAsync(user, Token, Password);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
            {
                ModelState.AddModelError("", error.Description);
            }

            return Page();
        }

        // Using the emailed link proves they own the address. MFA, if on, is still required to sign in.
        user.EmailConfirmed = true;
        user.LockoutEnd = null;
        user.AccessFailedCount = 0;
        await users.UpdateAsync(user);
        await security.RevokeAppAccessAsync(user);
        emails.SendSecurityNotice(user, "Your password was reset.");
        logger.LogInformation("User {UserId} reset their password", user.Id);
        TempData["Status"] = "Your password is changed. Sign in with the new one.";
        return RedirectToPage("Login");
    }
}
