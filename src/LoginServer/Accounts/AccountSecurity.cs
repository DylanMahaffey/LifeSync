using LoginServer.Data;
using Microsoft.AspNetCore.Identity;
using OpenIddict.Abstractions;

namespace LoginServer.Accounts;

public class AccountSecurity(
    UserManager<ApplicationUser> users,
    IPasswordHasher<ApplicationUser> hasher,
    IOpenIddictTokenManager tokens,
    IOpenIddictAuthorizationManager authorizations)
{
    private static string? _decoyHash;

    /// <summary>Checks a password outside the login page, counting failures towards account lockout.</summary>
    public async Task<bool> VerifyPasswordAsync(ApplicationUser user, string password)
    {
        if (await users.IsLockedOutAsync(user))
        {
            SpendPasswordCheckTime(password);
            return false;
        }

        if (await users.CheckPasswordAsync(user, password))
        {
            return true;
        }

        await users.AccessFailedAsync(user);
        return false;
    }

    /// <summary>
    /// Does the same work as a real password check, so response times don't reveal which emails are registered.
    /// </summary>
    public void SpendPasswordCheckTime(string password)
    {
        var nobody = new ApplicationUser { DisplayName = "" };
        _decoyHash ??= hasher.HashPassword(nobody, Guid.NewGuid().ToString());
        hasher.VerifyHashedPassword(nobody, _decoyHash, password);
    }

    /// <summary>
    /// Stops every app from renewing its access for this user. Access tokens already issued last until they expire.
    /// </summary>
    public async Task RevokeAppAccessAsync(ApplicationUser user)
    {
        var subject = user.Id.ToString();
        await authorizations.RevokeBySubjectAsync(subject);
        await tokens.RevokeBySubjectAsync(subject);
    }
}
