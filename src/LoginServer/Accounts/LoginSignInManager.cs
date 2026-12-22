using System.Globalization;
using System.Security.Claims;
using LoginServer.Data;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace LoginServer.Accounts;

/// <summary>
/// Records when the user really signed in. The cookie's own issue date moves forward every time it is
/// renewed, so it can't be used for the OpenID Connect <c>auth_time</c> claim or <c>max_age</c>.
/// </summary>
public class LoginSignInManager(
    UserManager<ApplicationUser> userManager,
    IHttpContextAccessor contextAccessor,
    IUserClaimsPrincipalFactory<ApplicationUser> claimsFactory,
    IOptions<IdentityOptions> options,
    ILogger<SignInManager<ApplicationUser>> logger,
    IAuthenticationSchemeProvider schemes,
    IUserConfirmation<ApplicationUser> confirmation)
    : SignInManager<ApplicationUser>(userManager, contextAccessor, claimsFactory, options, logger, schemes, confirmation)
{
    private const string AuthTimeKey = "auth_time";

    public override Task SignInWithClaimsAsync(
        ApplicationUser user, AuthenticationProperties? authenticationProperties, IEnumerable<Claim> additionalClaims)
    {
        // RefreshSignInAsync passes the existing properties through, which keeps the original time.
        authenticationProperties ??= new AuthenticationProperties();
        authenticationProperties.Items.TryAdd(
            AuthTimeKey, DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture));
        return base.SignInWithClaimsAsync(user, authenticationProperties, additionalClaims);
    }

    public static DateTimeOffset? GetAuthTime(AuthenticationProperties? properties) =>
        properties?.Items.TryGetValue(AuthTimeKey, out var value) == true
        && long.TryParse(value, CultureInfo.InvariantCulture, out var seconds)
            ? DateTimeOffset.FromUnixTimeSeconds(seconds)
            : null;
}
