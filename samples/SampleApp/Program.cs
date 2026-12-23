using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddAuthentication(options =>
    {
        options.DefaultScheme = CookieAuthenticationDefaults.AuthenticationScheme;
        options.DefaultChallengeScheme = OpenIdConnectDefaults.AuthenticationScheme;
    })
    .AddCookie(options =>
    {
        options.Cookie.Name = "__Host-sample";
        options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    })
    .AddOpenIdConnect(options =>
    {
        builder.Configuration.GetSection("Login").Bind(options); // Authority, ClientId, ClientSecret
        options.ResponseType = "code";
        options.ResponseMode = "query";
        options.UsePkce = true;
        options.Scope.Add("email"); // "openid" and "profile" are included by default.
        options.SaveTokens = true; // Lets sign-out identify the user to the login server.
        options.GetClaimsFromUserInfoEndpoint = true;
        options.MapInboundClaims = false;
        options.TokenValidationParameters.NameClaimType = "name";
    });
builder.Services.AddAuthorization();

var app = builder.Build();
app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/", (HttpContext context) => Page("Sample app", context.User.Identity?.IsAuthenticated == true
    ? $"""<p>Hello, {Encode(context.User.Identity.Name)}</p><p><a href="/me">My details</a></p><form method="post" action="/logout"><button>Sign out</button></form>"""
    : """<p>You're not signed in.</p><p><a href="/me">Sign in</a></p>"""));

app.MapGet("/me", (HttpContext context) => Page("My details",
    "<dl>" + string.Concat(context.User.Claims.Select(claim =>
        $"<dt>{Encode(claim.Type)}</dt><dd>{Encode(claim.Value)}</dd>")) + """</dl><p><a href="/">Home</a></p>"""))
    .RequireAuthorization();

// The SameSite=Lax cookie isn't sent with posts from other sites, so they can't trigger this.
app.MapPost("/logout", (HttpContext context) => context.User.Identity?.IsAuthenticated == true
    ? Results.SignOut(new AuthenticationProperties { RedirectUri = "/" },
        [CookieAuthenticationDefaults.AuthenticationScheme, OpenIdConnectDefaults.AuthenticationScheme])
    : Results.Redirect("/"));

app.MapFallback(() => Page("Page not found", """<p><a href="/">Home</a></p>""", StatusCodes.Status404NotFound));
app.Run();

static string Encode(string? value) => HtmlEncoder.Default.Encode(value ?? "");

static IResult Page(string title, string body, int statusCode = StatusCodes.Status200OK) => Results.Content(
    $"""<!DOCTYPE html><html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1"><title>{title}</title></head><body style="overflow-wrap:anywhere"><main><h1>{title}</h1>{body}</main></body></html>""",
    "text/html; charset=utf-8", statusCode: statusCode);

namespace SampleApp
{
    /// <summary>Lets the end-to-end tests find this app.</summary>
    public sealed class AppMarker;
}
