using System.Collections.Immutable;
using System.Net;
using LoginServer.Accounts;
using LoginServer.Data;
using LoginServer.Hosting;
using LoginServer.OpenId;
using OpenIddict.Abstractions;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace LoginServer.Tests;

public class UnitTests
{
    private static readonly ApplicationUser User = new()
    {
        Id = Guid.NewGuid(),
        Email = "ada@example.test",
        EmailConfirmed = true,
        Handle = "ada",
        DisplayName = "Ada",
        GivenName = "Ada",
    };

    [Theory]
    [InlineData("203.0.113.9", "203.0.113.9")]
    [InlineData("::ffff:203.0.113.9", "203.0.113.9")]
    [InlineData("2001:db8:1:2:aaaa::1", "20010DB800010002")]
    [InlineData("2001:db8:1:2:bbbb::2", "20010DB800010002")]
    [InlineData(null, "unknown")]
    public void Rate_limits_group_callers_by_network(string? address, string expected) =>
        Assert.Equal(expected, RequestLimits.CallerKey(address is null ? null : IPAddress.Parse(address)));

    [Theory]
    [InlineData("lovelace@example.test", "my-LOVELACE-password", false)]
    [InlineData("lovelace@example.test", "correct horse battery", true)]
    [InlineData("al@example.test", "royal palace garden", true)] // Too short to be a meaningful match.
    public async Task Passwords_cannot_contain_the_email_name(string email, string password, bool allowed)
    {
        var user = new ApplicationUser { Email = email, DisplayName = "" };
        var result = await new PersonalInfoPasswordValidator().ValidateAsync(null!, user, password);
        Assert.Equal(allowed, result.Succeeded);
    }

    [Fact]
    public void Web_clients_are_confidential_and_require_pkce()
    {
        var descriptor = new ClientOptions { ClientId = "a", DisplayName = "A", ClientSecret = "s" }.ToDescriptor();
        Assert.Equal(ClientTypes.Confidential, descriptor.ClientType);
        Assert.Contains(Requirements.Features.ProofKeyForCodeExchange, descriptor.Requirements);
    }

    [Fact]
    public void Native_clients_are_public() =>
        Assert.Equal(ClientTypes.Public,
            new ClientOptions { ClientId = "a", DisplayName = "A", Native = true }.ToDescriptor().ClientType);

    [Theory]
    [InlineData(false, null)]
    [InlineData(true, "secret")]
    public void Misconfigured_clients_are_rejected(bool native, string? secret) =>
        Assert.Throws<InvalidOperationException>(() =>
            new ClientOptions { ClientId = "a", DisplayName = "A", Native = native, ClientSecret = secret }.ToDescriptor());

    [Theory]
    [InlineData("app", "workouts", "workouts")] // An ID token for an app named "workouts" would look like it is for the service.
    [InlineData("workouts-api", "workouts-api", "workouts-api")]
    [InlineData("app", "workouts-api", "workout-api")] // Misspelled for the app.
    public void Misconfigured_services_are_rejected(string app, string service, string usedByApp) =>
        Assert.Throws<InvalidOperationException>(() => new LoginServerOptions
        {
            PublicUrl = new Uri("https://login.test"),
            Services = [service],
            Clients = [new ClientOptions { ClientId = app, DisplayName = "App", Services = [usedByApp] }],
        }.CheckServices());

    [Fact]
    public void Only_requested_scopes_release_personal_details()
    {
        var principal = UserClaims.CreatePrincipal(User, [Scopes.OpenId, Scopes.Email], authTime: 5);
        Assert.Equal(User.Email, principal.GetClaim(Claims.Email));
        Assert.Null(principal.GetClaim(Claims.Name));

        var info = UserClaims.CreateUserInfo(User, principal);
        Assert.Equal([Claims.Subject, Claims.Email, Claims.EmailVerified], info.Keys);
    }

    [Fact]
    public void Access_tokens_carry_only_the_user_id()
    {
        ImmutableArray<string> scopes = [Scopes.OpenId, Scopes.Email, Scopes.Profile];
        var inAccessToken = UserClaims.CreatePrincipal(User, scopes, authTime: 5).Claims
            .Where(claim => claim.HasDestination(Destinations.AccessToken)).Select(claim => claim.Type);
        Assert.Equal([Claims.Subject], inAccessToken);
    }
}
