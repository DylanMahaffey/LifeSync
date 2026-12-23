using LoginServer.Hosting;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace LoginServer.Accounts;

/// <summary>
/// Remembers which app someone came from, so they get back to it after creating an account or resetting a password.
/// Links carry only the app's ID. Its address comes from configuration, so a link can't send anyone to another site.
/// </summary>
public class SourceApp(IOptions<LoginServerOptions> options)
{
    /// <summary>The app's ID, or null if it isn't one of ours.</summary>
    public string? Known(string? app) => Find(app)?.ClientId;

    /// <summary>Where to sign in: through the app if it's known, or else directly on this server.</summary>
    public string SignInAddress(string? app) => Find(app)?.SignInUrl?.AbsoluteUri ?? "/account/login";

    /// <summary>The app that sent someone to the sign-in page.</summary>
    public string? FromReturnUrl(string? returnUrl) =>
        returnUrl?.Split('?', 2) is [_, var query]
            ? Known(QueryHelpers.ParseQuery(query).GetValueOrDefault(Parameters.ClientId))
            : null;

    private ClientOptions? Find(string? app) => options.Value.Clients.Find(client => client.ClientId == app);
}
