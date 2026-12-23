using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;

var builder = WebApplication.CreateBuilder(args);
var login = builder.Configuration.GetSection("Login"); // Authority, ClientId, ClientSecret

// The server signs people in and remembers them with a cookie that scripts can't read, so tokens never reach the page.
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.Cookie.Name = "__Host-recipes";
        options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    })
    .AddOpenIdConnect(options =>
    {
        login.Bind(options);
        options.ResponseType = "code";
        options.ResponseMode = "query";
        options.SaveTokens = true; // Lets sign-out identify the user to the login server.
        options.GetClaimsFromUserInfoEndpoint = true;
        options.MapInboundClaims = false;
        options.TokenValidationParameters.NameClaimType = "name";
        options.Events.OnRemoteFailure = context =>
        {
            // For example, the sign-in page was left open too long. The failure is already in the log.
            context.Response.Redirect("/");
            context.HandleResponse();
            return Task.CompletedTask;
        };
    });

var app = builder.Build();

app.Use((context, next) =>
{
    var headers = context.Response.Headers;
    headers.XContentTypeOptions = "nosniff";
    headers["Referrer-Policy"] = "same-origin";
    headers.ContentSecurityPolicy =
        "default-src 'none'; script-src 'self'; style-src 'self'; img-src 'self'; connect-src 'self'; base-uri 'none'; frame-ancestors 'none'";
    // Browsers check for a new version of each page, but keep its scripts and styles, whose names change when they do.
    // Answers about a person are never stored.
    headers.CacheControl = context.Request.Path.StartsWithSegments("/assets") ? "public, max-age=31536000, immutable"
        : context.Request.Path.StartsWithSegments("/api") ? "no-store"
        : "no-cache";
    return next(context);
});
if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseFileServer(); // The React pages, built from the web folder.
app.UseRouting(); // After the files, so that the fallbacks below only get what isn't a file.
app.UseAuthentication();

// Anyone may ask. The name is null for someone who isn't signed in.
app.MapGet("/api/me", (ClaimsPrincipal user) => new { user.Identity?.Name });

app.MapGet("/sign-in", () => Results.Challenge(
    new AuthenticationProperties { RedirectUri = "/" }, [OpenIdConnectDefaults.AuthenticationScheme]));

app.MapGet("/create-account", () => Results.Redirect($"{login["Authority"]}/account/register?app={login["ClientId"]}"));

// The SameSite=Lax cookie isn't sent with posts from other sites, so they can't trigger this.
app.MapPost("/sign-out", (ClaimsPrincipal user) => user.Identity?.IsAuthenticated == true
    ? Results.SignOut(new AuthenticationProperties { RedirectUri = "/" },
        [CookieAuthenticationDefaults.AuthenticationScheme, OpenIdConnectDefaults.AuthenticationScheme])
    : Results.Redirect("/"));

// The React app shows its "page not found" page. When it gets more pages, list their addresses here to answer with 200.
app.MapFallback(context =>
{
    context.Response.StatusCode = StatusCodes.Status404NotFound;
    context.Response.ContentType = "text/html; charset=utf-8";
    return context.Response.SendFileAsync(app.Environment.WebRootFileProvider.GetFileInfo("index.html"));
});
app.MapFallback("/api/{*path}", () => Results.NotFound());
app.Run();

namespace Recipes
{
    /// <summary>Lets the end-to-end tests find this app.</summary>
    public sealed class AppMarker;
}
