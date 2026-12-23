using LoginServer.Data;
using LoginServer.Email;
using LoginServer.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;

namespace LoginServer.Accounts;

public class AccountEmails(
    UserManager<ApplicationUser> users, IEmailQueue queue, SourceApp source, IOptions<LoginServerOptions> options)
{
    public async Task SendConfirmationAsync(ApplicationUser user, string? app)
    {
        var link = Link("/account/confirm-email", user, await users.GenerateEmailConfirmationTokenAsync(user), app);
        Send(user, "Confirm your email",
            $"Confirm your email address to finish creating your account:\n\n{link}\n\n" +
            "If you didn't create an account, ignore this message.");
    }

    public async Task SendAlreadyRegisteredAsync(ApplicationUser user, string? app)
    {
        if (!user.EmailConfirmed)
        {
            await SendConfirmationAsync(user, app);
            return;
        }

        Send(user, "You already have an account",
            "Someone tried to create an account with this email address, but you already have one.\n\n" +
            $"Sign in: {Url(source.SignInAddress(app))}\nForgot your password? {Url("/account/forgot-password")}\n\n" +
            "If this wasn't you, no action is needed.");
    }

    public async Task SendPasswordResetAsync(ApplicationUser user, string? app)
    {
        var link = Link("/account/reset-password", user, await users.GeneratePasswordResetTokenAsync(user), app);
        Send(user, "Reset your password",
            $"Choose a new password:\n\n{link}\n\nIf you didn't ask for this, ignore this message.");
    }

    public void SendSecurityNotice(ApplicationUser user, string change) =>
        Send(user, "Your account security changed",
            $"{change}\n\nIf this wasn't you, reset your password now: {Url("/account/forgot-password")}");

    private void Send(ApplicationUser user, string subject, string body) =>
        queue.Enqueue(new EmailMessage(user.Email!, subject, body));

    // Built from configuration, never from the request's Host header, which an attacker can control.
    private string Url(string path) => new Uri(options.Value.PublicUrl, path).AbsoluteUri;

    private string Link(string path, ApplicationUser user, string token, string? app) =>
        QueryHelpers.AddQueryString(Url(path), new Dictionary<string, string?>
        {
            ["userId"] = user.Id.ToString(),
            ["token"] = token,
            ["app"] = source.Known(app),
        });
}
