using LoginServer.Data;
using Microsoft.AspNetCore.Identity;

namespace LoginServer.Accounts;

/// <summary>Rejects passwords built around the user's own email address.</summary>
public class PersonalInfoPasswordValidator : IPasswordValidator<ApplicationUser>
{
    public Task<IdentityResult> ValidateAsync(
        UserManager<ApplicationUser> manager, ApplicationUser user, string? password)
    {
        var localPart = user.Email?.Split('@')[0];
        var containsEmail = localPart is { Length: >= 4 }
            && password?.Contains(localPart, StringComparison.OrdinalIgnoreCase) == true;

        return Task.FromResult(containsEmail
            ? IdentityResult.Failed(new IdentityError
            {
                Code = "PasswordContainsEmail",
                Description = "Choose a password that doesn't contain your email address.",
            })
            : IdentityResult.Success);
    }
}
