using System.ComponentModel.DataAnnotations;
using LoginServer.Accounts;
using LoginServer.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace LoginServer.Pages.Account;

/// <summary>
/// Asks for a username after the first sign-in. Registration can't ask: whether the username was taken afterwards
/// would show whether the email address already had an account.
/// </summary>
public class UsernameModel(UserManager<ApplicationUser> users, ILogger<UsernameModel> logger) : PageModel
{
    [BindProperty(SupportsGet = true)]
    public string? ReturnUrl { get; set; }

    [BindProperty, Required, StringLength(Usernames.Longest, MinimumLength = Usernames.Shortest)]
    [RegularExpression(Usernames.Pattern, ErrorMessage = "Use only letters and numbers, with single hyphens between them.")]
    public string Username { get; set; } = "";

    public async Task<IActionResult> OnGetAsync()
    {
        ModelState.Clear();
        return await users.GetUserAsync(User) switch
        {
            null => Challenge(),
            { Handle: null } => Page(),
            _ => GoOn(),
        };
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (await users.GetUserAsync(User) is not { } user)
        {
            return Challenge();
        }

        if (user.Handle is not null)
        {
            return GoOn();
        }

        if (!ModelState.IsValid)
        {
            return Page();
        }

        user.Handle = Usernames.Normalize(Username);
        user.UpdatedAtUtc = DateTime.UtcNow;
        if (Usernames.IsReserved(user.Handle) || !await SaveAsync(user))
        {
            ModelState.AddModelError(nameof(Username), "That username isn't available. Try another one.");
            return Page();
        }

        logger.LogInformation("User {UserId} chose a username", user.Id);
        return GoOn();
    }

    // The database decides whether a username is taken, so two people can't get the same one at the same moment.
    private async Task<bool> SaveAsync(ApplicationUser user)
    {
        try
        {
            return (await users.UpdateAsync(user)).Succeeded;
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return false;
        }
    }

    private LocalRedirectResult GoOn() => LocalRedirect(Url.IsLocalUrl(ReturnUrl) ? ReturnUrl : "/");
}
