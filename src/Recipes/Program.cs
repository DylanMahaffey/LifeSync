var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

app.Use((context, next) =>
{
    var headers = context.Response.Headers;
    headers.XContentTypeOptions = "nosniff";
    headers["Referrer-Policy"] = "same-origin";
    headers.ContentSecurityPolicy =
        "default-src 'none'; script-src 'self'; style-src 'self'; img-src 'self'; base-uri 'none'; frame-ancestors 'none'";
    // Browsers check for a new version of each page, but keep its scripts and styles, whose names change when they do.
    headers.CacheControl = context.Request.Path.StartsWithSegments("/assets") ? "public, max-age=31536000, immutable" : "no-cache";
    return next(context);
});
if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseFileServer(); // The React pages, built from the web folder.
app.Run();

namespace Recipes
{
    /// <summary>Lets the end-to-end tests find this app.</summary>
    public sealed class AppMarker;
}
