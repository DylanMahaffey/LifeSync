using LoginServer.Accounts;
using LoginServer.Email;

namespace LoginServer.Pages.Account;

public class CheckEmailModel(IEmailTransport transport, SourceApp source) : FromAppModel(source)
{
    /// <summary>True only in development, when emails go to the console instead of being sent.</summary>
    public bool EmailsArePrinted => transport is ConsoleEmailTransport;
}
