using System.ComponentModel.DataAnnotations;
using LoginServer.Accounts;
using LoginServer.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace LoginServer.Pages.Account;

public class RegisterModel(
    UserManager<ApplicationUser> users, AccountSecurity security, AccountEmails emails, SourceApp source,
    ILogger<RegisterModel> logger)
    : FromAppModel(source)
{
    [BindProperty, Required, StringLength(100), Display(Name = "Name")]
    public string DisplayName { get; set; } = "";

    [BindProperty, Required, EmailAddress, StringLength(256)]
    public string Email { get; set; } = "";

    [BindProperty, Required, StringLength(128), DataType(DataType.Password)]
    public string Password { get; set; } = "";

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid)
        {
            return Page();
        }

        var user = new ApplicationUser
        {
            UserName = Email.Trim(),
            Email = Email.Trim(),
            DisplayName = DisplayName.Trim(),
        };

        // Checked before looking the email up, so the answer is the same whether or not it's registered.
        foreach (var validator in users.PasswordValidators)
        {
            AddErrors(await validator.ValidateAsync(users, user, Password));
        }

        if (!ModelState.IsValid)
        {
            return Page();
        }

        if (await users.FindByEmailAsync(user.Email) is { } existing)
        {
            security.SpendPasswordCheckTime(Password);
            await emails.SendAlreadyRegisteredAsync(existing, App);
            return RedirectToPage("CheckEmail", new { App });
        }

        var result = await users.CreateAsync(user, Password);
        if (!result.Succeeded)
        {
            AddErrors(result);
            return Page();
        }

        logger.LogInformation("User {UserId} registered", user.Id);
        await emails.SendConfirmationAsync(user, App);
        return RedirectToPage("CheckEmail", new { App });
    }

    private void AddErrors(IdentityResult result)
    {
        foreach (var error in result.Errors)
        {
            ModelState.AddModelError("", error.Description);
        }
    }
}
