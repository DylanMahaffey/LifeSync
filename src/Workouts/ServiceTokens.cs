using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;

namespace Workouts;

/// <summary>
/// Lets other apps ask for someone's data, with an access token that the login server made for this service alone. Such a
/// token only works at the addresses that use <see cref="Policy"/>, and the sign-in cookie doesn't work there.
/// </summary>
public static class ServiceTokens
{
    /// <summary>What the login server calls this service, in LoginServer:Services.</summary>
    public const string Service = "workouts-api";

    public static readonly AuthorizationPolicy Policy = new AuthorizationPolicyBuilder(JwtBearerDefaults.AuthenticationScheme)
        .RequireAuthenticatedUser()
        .RequireAssertion(context => context.User.FindFirstValue("scope")?.Split(' ').Contains(Service) == true)
        .Build();

    /// <summary>Uses the setting Login:Authority, where it also finds the keys that check a token's signature.</summary>
    public static void AddServiceTokens(this WebApplicationBuilder builder) =>
        builder.Services.AddAuthentication().AddJwtBearer(options =>
        {
            options.Authority = builder.Configuration["Login:Authority"];
            options.Audience = Service;
            options.MapInboundClaims = false;
            options.TokenValidationParameters.ValidTypes = ["at+jwt"]; // Not an ID token, which an app gets to know who signed in.
            options.TokenValidationParameters.ClockSkew = TimeSpan.FromMinutes(1); // For clocks that differ. Five without this.
        });
}
