using Microsoft.AspNetCore.Identity;

namespace LoginServer.Data;

/// <summary>The central profile. App-specific data belongs in each app's own service, keyed by <c>sub</c>.</summary>
public class ApplicationUser : IdentityUser<Guid>
{
    /// <summary>
    /// The public username, or null until the person has chosen one. Identity's own <c>UserName</c> is the email address,
    /// which stays private.
    /// </summary>
    public string? Handle { get; set; }

    public required string DisplayName { get; set; }
    public string? GivenName { get; set; }
    public string? FamilyName { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
}
