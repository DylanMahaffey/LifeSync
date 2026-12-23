using System.ComponentModel.DataAnnotations;
using LoginServer.Accounts;
using LoginServer.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace LoginServer.Pages.Account;

public class ForgotPasswordModel(UserManager<ApplicationUser> users, AccountEmails emails, SourceApp source)
    : FromAppModel(source)
{
    [BindProperty, Required, EmailAddress, StringLength(256)]
    public string Email { get; set; } = "";

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid)
        {
            return Page();
        }

        if (await users.FindByEmailAsync(Email.Trim()) is { } user)
        {
            await emails.SendPasswordResetAsync(user, App);
        }

        return RedirectToPage("CheckEmail", new { App });
    }
}
