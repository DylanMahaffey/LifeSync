using System.ComponentModel.DataAnnotations;
using LoginServer.Accounts;
using LoginServer.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace LoginServer.Pages.Account;

public class ProfileModel(LoginSignInManager signIn) : PageModel
{
    public string Email { get; private set; } = "";
    public string? Username { get; private set; }
    public bool MfaEnabled { get; private set; }

    [BindProperty, Required, StringLength(100), Display(Name = "Display name")]
    public string DisplayName { get; set; } = "";

    [BindProperty, StringLength(100), Display(Name = "Given name (optional)")]
    public string? GivenName { get; set; }

    [BindProperty, StringLength(100), Display(Name = "Family name (optional)")]
    public string? FamilyName { get; set; }

    public async Task<IActionResult> OnGetAsync()
    {
        if (await LoadAsync() is not { } user)
        {
            return Challenge();
        }

        (DisplayName, GivenName, FamilyName) = (user.DisplayName, user.GivenName, user.FamilyName);
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (await LoadAsync() is not { } user)
        {
            return Challenge();
        }

        if (!ModelState.IsValid)
        {
            return Page();
        }

        (user.DisplayName, user.GivenName, user.FamilyName) =
            (DisplayName.Trim(), GivenName?.Trim(), FamilyName?.Trim());
        user.UpdatedAtUtc = DateTime.UtcNow;
        var result = await signIn.UserManager.UpdateAsync(user);
        if (!result.Succeeded)
        {
            ModelState.AddModelError("", "Your profile changed somewhere else. Reload the page and try again.");
            return Page();
        }

        TempData["Status"] = "Profile saved.";
        return RedirectToPage();
    }

    private async Task<ApplicationUser?> LoadAsync()
    {
        var user = await signIn.UserManager.GetUserAsync(User);
        Email = user?.Email ?? "";
        Username = user?.Handle;
        MfaEnabled = user?.TwoFactorEnabled ?? false;
        return user;
    }
}
