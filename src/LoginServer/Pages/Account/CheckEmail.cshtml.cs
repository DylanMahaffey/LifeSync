using LoginServer.Email;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace LoginServer.Pages.Account;

public class CheckEmailModel(IEmailTransport transport) : PageModel
{
    /// <summary>True only in development, when emails go to the console instead of being sent.</summary>
    public bool EmailsArePrinted => transport is ConsoleEmailTransport;
}
