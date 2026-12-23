using LoginServer.Accounts;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace LoginServer.Pages.Account;

/// <summary>A page that remembers which app someone came from.</summary>
public abstract class FromAppModel(SourceApp source) : PageModel
{
    /// <summary>The app's ID.</summary>
    [BindProperty(SupportsGet = true)]
    public string? App { get; set; }

    public string SignInAddress => source.SignInAddress(App);

    public void OnGet() => ModelState.Clear();
}

/// <summary>A page opened from a link in an email.</summary>
public abstract class EmailLinkModel(SourceApp source) : FromAppModel(source)
{
    [BindProperty(SupportsGet = true)]
    public string UserId { get; set; } = "";

    [BindProperty(SupportsGet = true)]
    public string Token { get; set; } = "";
}
