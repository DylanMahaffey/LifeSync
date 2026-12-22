using System.ComponentModel.DataAnnotations;
using LoginServer.Accounts;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace LoginServer.Pages.Account;

public class ChangePasswordModel(
    LoginSignInManager signIn, AccountSecurity security, AccountEmails emails) : PageModel
{
    [BindProperty, Required, StringLength(128), DataType(DataType.Password), Display(Name = "Current password")]
    public string CurrentPassword { get; set; } = "";

    [BindProperty, Required, StringLength(128), DataType(DataType.Password), Display(Name = "New password")]
    public string NewPassword { get; set; } = "";

    public async Task<IActionResult> OnPostAsync()
    {
        if (await signIn.UserManager.GetUserAsync(User) is not { } user)
        {
            return Challenge();
        }

        if (!ModelState.IsValid)
        {
            return Page();
        }

        if (!await security.VerifyPasswordAsync(user, CurrentPassword))
        {
            ModelState.AddModelError("", "The current password is wrong, or there were too many attempts.");
            return Page();
        }

        var result = await signIn.UserManager.ChangePasswordAsync(user, CurrentPassword, NewPassword);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
            {
                ModelState.AddModelError("", error.Description);
            }

            return Page();
        }

        await security.RevokeAppAccessAsync(user);
        await signIn.RefreshSignInAsync(user); // Keeps this browser signed in; the others are signed out.
        emails.SendSecurityNotice(user, "Your password was changed.");
        TempData["Status"] = "Password changed. Other devices will be signed out.";
        return RedirectToPage("Profile");
    }
}
