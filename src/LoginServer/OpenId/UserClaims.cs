using System.Collections.Immutable;
using System.Security.Claims;
using LoginServer.Data;
using OpenIddict.Abstractions;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace LoginServer.OpenId;

public static class UserClaims
{
    public static ClaimsPrincipal CreatePrincipal(ApplicationUser user, ImmutableArray<string> scopes, long? authTime)
    {
        var identity = new ClaimsIdentity("LoginServer", Claims.Name, Claims.Role);
        identity.SetScopes(scopes);
        identity.SetClaim(Claims.Subject, user.Id.ToString());
        if (authTime is not null)
        {
            identity.SetClaim(Claims.AuthenticationTime, authTime.Value);
        }

        if (scopes.Contains(Scopes.Email))
        {
            identity.SetClaim(Claims.Email, user.Email).SetClaim(Claims.EmailVerified, user.EmailConfirmed);
        }

        if (scopes.Contains(Scopes.Profile))
        {
            identity.SetClaim(Claims.Name, user.DisplayName)
                .SetClaim(Claims.PreferredUsername, user.Handle)
                .SetClaim(Claims.GivenName, user.GivenName)
                .SetClaim(Claims.FamilyName, user.FamilyName);
        }

        // Access tokens reach other services, so they identify the user and carry nothing personal.
        identity.SetDestinations(claim => claim.Type == Claims.Subject
            ? [Destinations.AccessToken, Destinations.IdentityToken]
            : [Destinations.IdentityToken]);
        return new ClaimsPrincipal(identity);
    }

    public static Dictionary<string, object> CreateUserInfo(ApplicationUser user, ClaimsPrincipal token)
    {
        var info = new Dictionary<string, object> { [Claims.Subject] = user.Id.ToString() };
        if (token.HasScope(Scopes.Email))
        {
            info[Claims.Email] = user.Email!;
            info[Claims.EmailVerified] = user.EmailConfirmed;
        }

        if (token.HasScope(Scopes.Profile))
        {
            info[Claims.Name] = user.DisplayName;
            info[Claims.UpdatedAt] =
                new DateTimeOffset(DateTime.SpecifyKind(user.UpdatedAtUtc, DateTimeKind.Utc)).ToUnixTimeSeconds();
            if (user.Handle is not null) info[Claims.PreferredUsername] = user.Handle;
            if (user.GivenName is not null) info[Claims.GivenName] = user.GivenName;
            if (user.FamilyName is not null) info[Claims.FamilyName] = user.FamilyName;
        }

        return info;
    }
}
