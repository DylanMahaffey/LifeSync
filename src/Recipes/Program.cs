using System.Security.Claims;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.EntityFrameworkCore;
using Recipes;
using Recipes.Data;
using Recipes.Foods;

var builder = WebApplication.CreateBuilder(args);
var login = builder.Configuration.GetSection("Login"); // Authority, ClientId, ClientSecret

var connectionString = builder.Configuration.GetConnectionString("Recipes")
    ?? throw new InvalidOperationException("ConnectionStrings:Recipes is missing.");
builder.Services.AddDbContext<RecipesDbContext>(db => db.UseNpgsql(connectionString));
builder.Services.AddValidation(); // Checks what people send against the rules in RecipeInput.
builder.Services.ConfigureHttpJsonOptions(json => json.SerializerOptions.Converters.Add(
    new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false)));

// The server signs people in and remembers them with a cookie that scripts can't read, so tokens never reach the page.
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.Cookie.Name = "__Host-recipes";
        options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        options.Events.OnValidatePrincipal = context =>
        {
            // Someone who signed in before there were usernames has to sign in again.
            if (!context.Principal!.HasClaim(claim => claim.Type == "preferred_username"))
            {
                context.RejectPrincipal();
            }

            return Task.CompletedTask;
        };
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
        options.Events.OnTicketReceived = context =>
        {
            var person = context.Principal!;
            return context.HttpContext.RequestServices.GetRequiredService<RecipesDbContext>().SavePersonAsync(
                Guid.Parse(person.FindFirstValue("sub")!), person.FindFirstValue("preferred_username")!,
                context.HttpContext.RequestAborted);
        };
        options.Events.OnRemoteFailure = context =>
        {
            // For example, the sign-in page was left open too long. The failure is already in the log.
            context.Response.Redirect("/");
            context.HandleResponse();
            return Task.CompletedTask;
        };
    });
builder.Services.AddAuthorization();

var app = builder.Build();

if (app.Environment.IsDevelopment() || app.Environment.IsEnvironment("Testing"))
{
    // Elsewhere, migrations are a deliberate deployment step. Missing addresses can't exist there: the first deployment
    // already has them.
    await using var scope = app.Services.CreateAsyncScope();
    var db = scope.ServiceProvider.GetRequiredService<RecipesDbContext>();
    await db.Database.MigrateAsync();
    await db.AddMissingAddressesAsync(app.Lifetime.ApplicationStopping);
}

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
app.UseAuthorization();

// Anyone may ask. Both are null for someone who isn't signed in.
app.MapGet("/api/me", (ClaimsPrincipal user) => new
{
    user.Identity?.Name,
    Username = user.FindFirstValue("preferred_username"),
});
app.MapRecipes();
app.MapFoods();

app.MapGet("/sign-in", () => Results.Challenge(
    new AuthenticationProperties { RedirectUri = "/" }, [OpenIdConnectDefaults.AuthenticationScheme]));

app.MapGet("/create-account", () => Results.Redirect($"{login["Authority"]}/account/register?app={login["ClientId"]}"));

// The SameSite=Lax cookie isn't sent with posts from other sites, so they can't trigger this.
app.MapPost("/sign-out", (ClaimsPrincipal user) => user.Identity?.IsAuthenticated == true
    ? Results.SignOut(new AuthenticationProperties { RedirectUri = "/" },
        [CookieAuthenticationDefaults.AuthenticationScheme, OpenIdConnectDefaults.AuthenticationScheme])
    : Results.Redirect("/"));

// The addresses of the React app's pages, apart from "/". They are the same as in web/src/routes.tsx.
app.MapGet("/recipes/new", SendReactAppAsync);
app.MapGet("/recipes/{username}", SendReactAppAsync);
app.MapGet("/recipes/{username}/{slug}", SendReactAppAsync);
app.MapGet("/recipes/{username}/{slug}/edit", SendReactAppAsync);
app.MapGet("/recipes/{username}/{slug}/delete", SendReactAppAsync);

// For any other address, the React app shows its "page not found" page. Without a pattern, this would leave out
// addresses with a dot, such as "/soup.html", and people would see an empty page.
app.MapFallback("/{*path}", context =>
{
    context.Response.StatusCode = StatusCodes.Status404NotFound;
    return SendReactAppAsync(context);
});
app.MapFallback("/api/{*path}", () => Results.NotFound());
app.Run();

Task SendReactAppAsync(HttpContext context)
{
    context.Response.ContentType = "text/html; charset=utf-8";
    return context.Response.SendFileAsync(app.Environment.WebRootFileProvider.GetFileInfo("index.html"));
}

namespace Recipes
{
    /// <summary>Lets the end-to-end tests find this app.</summary>
    public sealed class AppMarker;
}
