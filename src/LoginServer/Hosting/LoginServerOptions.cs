using OpenIddict.Abstractions;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace LoginServer.Hosting;

public class LoginServerOptions
{
    public const string Section = "LoginServer";

    /// <summary>The address users and apps reach this server at. Also the OpenID Connect issuer.</summary>
    public required Uri PublicUrl { get; set; }

    public int AccountPostsPerMinute { get; set; } = 20;
    public int TokenRequestsPerMinute { get; set; } = 600;

    /// <summary>Required outside development. The folder must be private and survive restarts.</summary>
    public string? DataProtectionKeysPath { get; set; }
    public CertificateOptions? SigningCertificate { get; set; }
    public CertificateOptions? EncryptionCertificate { get; set; }
    public SmtpOptions? Smtp { get; set; }
    public List<ClientOptions> Clients { get; set; } = [];

    /// <summary>The services that apps can ask an access token for, such as "workouts-api".</summary>
    public List<string> Services { get; set; } = [];

    /// <summary>
    /// The ending keeps services apart from apps and from scopes such as "email". An ID token is addressed to an app, so
    /// a service with the same name could mistake it for an access token.
    /// </summary>
    public void CheckServices()
    {
        const string ending = "-api";
        if (Services.Find(service => !service.EndsWith(ending, StringComparison.Ordinal)) is { } service)
        {
            throw new InvalidOperationException($"Service '{service}' needs a name that ends in {ending}.");
        }

        foreach (var client in Clients)
        {
            if (client.ClientId.EndsWith(ending, StringComparison.Ordinal))
            {
                throw new InvalidOperationException($"Client '{client.ClientId}' must not end in {ending}, as services do.");
            }

            if (client.Services.Except(Services).FirstOrDefault() is { } unknown)
            {
                throw new InvalidOperationException(
                    $"Client '{client.ClientId}' uses '{unknown}', which isn't in LoginServer:Services.");
            }
        }
    }
}

public class CertificateOptions
{
    public required string Path { get; set; }
    public string? Password { get; set; }
}

public class SmtpOptions
{
    public required string Host { get; set; }
    public int Port { get; set; } = 587;
    public required string From { get; set; }
    public string? UserName { get; set; }
    public string? Password { get; set; }
}

/// <summary>An app that is allowed to sign users in.</summary>
public class ClientOptions
{
    public required string ClientId { get; set; }
    public required string DisplayName { get; set; }

    /// <summary>Set for server-side web apps. Leave empty for mobile apps, which can't keep a secret.</summary>
    public string? ClientSecret { get; set; }
    public bool Native { get; set; }

    /// <summary>The address in the app that starts signing in. People go there after creating an account.</summary>
    public Uri? SignInUrl { get; set; }
    public List<Uri> RedirectUris { get; set; } = [];
    public List<Uri> PostLogoutRedirectUris { get; set; } = [];

    /// <summary>The services that this app may call for the people who sign in to it.</summary>
    public List<string> Services { get; set; } = [];

    public OpenIddictApplicationDescriptor ToDescriptor()
    {
        if (!Native && string.IsNullOrEmpty(ClientSecret))
        {
            throw new InvalidOperationException($"Client '{ClientId}' needs a ClientSecret, or Native set to true.");
        }

        if (Native && !string.IsNullOrEmpty(ClientSecret))
        {
            throw new InvalidOperationException($"Native client '{ClientId}' must not have a ClientSecret.");
        }

        var descriptor = new OpenIddictApplicationDescriptor
        {
            ClientId = ClientId,
            ClientSecret = Native ? null : ClientSecret,
            DisplayName = DisplayName,
            ApplicationType = Native ? ApplicationTypes.Native : ApplicationTypes.Web,
            ClientType = Native ? ClientTypes.Public : ClientTypes.Confidential,
            // These are all our own apps, so users aren't asked to approve each one.
            ConsentType = ConsentTypes.Implicit,
            Permissions =
            {
                Permissions.Endpoints.Authorization,
                Permissions.Endpoints.EndSession,
                Permissions.Endpoints.Revocation,
                Permissions.Endpoints.Token,
                Permissions.GrantTypes.AuthorizationCode,
                Permissions.GrantTypes.RefreshToken,
                Permissions.ResponseTypes.Code,
                Permissions.Scopes.Email,
                Permissions.Scopes.Profile,
            },
            Requirements = { Requirements.Features.ProofKeyForCodeExchange },
        };
        descriptor.Permissions.UnionWith(Services.Select(service => Permissions.Prefixes.Scope + service));
        descriptor.RedirectUris.UnionWith(RedirectUris);
        descriptor.PostLogoutRedirectUris.UnionWith(PostLogoutRedirectUris);
        return descriptor;
    }
}
