using LoginServer.Accounts;
using LoginServer.Data;
using LoginServer.Hosting;
using Microsoft.AspNetCore;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using OpenIddict.Abstractions;
using OpenIddict.Server.AspNetCore;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace LoginServer.OpenId;

/// <summary>
/// OpenIddict validates each request (client, redirect address, PKCE, tokens) before it gets here.
/// These handlers only decide who the user is and what to say about them.
/// </summary>
public static class OpenIdEndpoints
{
    private const string OpenIddictScheme = OpenIddictServerAspNetCoreDefaults.AuthenticationScheme;

    public static void MapOpenIdEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapMethods("/connect/authorize", ["GET", "POST"], AuthorizeAsync);
        app.MapPost("/connect/token", ExchangeAsync);
        app.MapMethods("/connect/userinfo", ["GET", "POST"], UserInfoAsync);
        app.MapMethods("/connect/logout", ["GET", "POST"], LogoutAsync);
    }

    private static async Task<IResult> AuthorizeAsync(HttpContext context, LoginSignInManager signIn)
    {
        var request = GetRequest(context);
        var session = await context.AuthenticateAsync(IdentityConstants.ApplicationScheme);
        var user = session.Succeeded ? await signIn.UserManager.GetUserAsync(session.Principal) : null;
        var authTime = LoginSignInManager.GetAuthTime(session.Properties);

        var tooOld = request.MaxAge is { } maxAge
            && (authTime is null || DateTimeOffset.UtcNow - authTime > TimeSpan.FromSeconds(maxAge));

        if (user is null || tooOld || request.HasPromptValue(PromptValues.Login))
        {
            if (request.HasPromptValue(PromptValues.None))
            {
                return Error(Errors.LoginRequired, "The user must sign in.");
            }

            // Drop the parameters that forced this login, or the user would be sent round in circles.
            // Apps that depend on a fresh login check the auth_time claim.
            return Results.Challenge(
                new AuthenticationProperties { RedirectUri = AddressWithout(Parameters.Prompt, Parameters.MaxAge) },
                [IdentityConstants.ApplicationScheme]);
        }

        if (!await signIn.CanSignInAsync(user))
        {
            return Error(Errors.AccessDenied, "This account can't sign in.");
        }

        // Apps use the username in their addresses, so nobody enters one without it.
        if (user.Handle is null)
        {
            return request.HasPromptValue(PromptValues.None)
                ? Error(Errors.InteractionRequired, "The user must choose a username.")
                : Results.Redirect("/account/username" + QueryString.Create("returnUrl", AddressWithout()));
        }

        var principal = UserClaims.CreatePrincipal(user, request.GetScopes(), authTime?.ToUnixTimeSeconds());
        return Results.SignIn(principal, authenticationScheme: OpenIddictScheme);

        // Where this request can continue later, whether it came as a link or as a form.
        string AddressWithout(params string[] names) => context.Request.Path + QueryString.Create(
            (context.Request.HasFormContentType ? context.Request.Form.ToList() : context.Request.Query.ToList())
            .Where(parameter => !names.Contains(parameter.Key)));
    }

    private static async Task<IResult> ExchangeAsync(
        HttpContext context, LoginSignInManager signIn, IOptions<LoginServerOptions> options)
    {
        // The principal comes from the authorization code or refresh token, which is already validated.
        var grant = (await context.AuthenticateAsync(OpenIddictScheme)).Principal!;
        var user = await signIn.UserManager.FindByIdAsync(grant.GetClaim(Claims.Subject)!);
        if (user is null || !await signIn.CanSignInAsync(user))
        {
            return Error(Errors.InvalidGrant, "This account can't sign in.");
        }

        long? authTime = long.TryParse(grant.GetClaim(Claims.AuthenticationTime), out var seconds) ? seconds : null;
        var principal = UserClaims.CreatePrincipal(user, grant.GetScopes(), authTime);

        // Each access token is for one recipient, so a service can't use a token that it receives on another service.
        // Only a refresh can ask for a service: OpenIddict refuses scopes that come with a code. After a refresh, the
        // access token has only the scopes that were asked for.
        var asked = GetRequest(context).GetScopes();
        var service = asked.FirstOrDefault(options.Value.Services.Contains);
        if (service is not null && asked.Length > 1)
        {
            return Error(Errors.InvalidScope, "A token for a service can't be combined with other scopes.");
        }

        // Always set one: without it, OpenIddict keeps the recipient of the refresh before this one.
        principal.SetResources(service ?? options.Value.PublicUrl.AbsoluteUri);
        return Results.SignIn(principal, authenticationScheme: OpenIddictScheme);
    }

    private static async Task<IResult> UserInfoAsync(HttpContext context, UserManager<ApplicationUser> users)
    {
        var token = (await context.AuthenticateAsync(OpenIddictScheme)).Principal!;
        var user = await users.FindByIdAsync(token.GetClaim(Claims.Subject)!);
        return user is null
            ? Results.Challenge(
                ErrorProperties(Errors.InvalidToken, "This account no longer exists."), [OpenIddictScheme])
            : Results.Json(UserClaims.CreateUserInfo(user, token));
    }

    private static async Task<IResult> LogoutAsync(HttpContext context, LoginSignInManager signIn)
    {
        // An ID token proves the request came from an app this user signed in to. Without one, any website
        // could sign people out, so ask the user instead.
        var hint = (await context.AuthenticateAsync(OpenIddictScheme)).Principal?.GetClaim(Claims.Subject);
        var current = signIn.UserManager.GetUserId(context.User);
        if (current is not null && hint != current)
        {
            return Results.Redirect("/account/logout");
        }

        await signIn.SignOutAsync();
        return Results.SignOut(new AuthenticationProperties { RedirectUri = "/" }, [OpenIddictScheme]);
    }

    private static OpenIddictRequest GetRequest(HttpContext context) =>
        context.GetOpenIddictServerRequest()
        ?? throw new InvalidOperationException("OpenIddict did not process this request.");

    private static IResult Error(string error, string description) =>
        Results.Forbid(ErrorProperties(error, description), [OpenIddictScheme]);

    private static AuthenticationProperties ErrorProperties(string error, string description) =>
        new(new Dictionary<string, string?>
        {
            [OpenIddictServerAspNetCoreConstants.Properties.Error] = error,
            [OpenIddictServerAspNetCoreConstants.Properties.ErrorDescription] = description,
        });
}
