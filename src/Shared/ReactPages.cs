using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;

namespace LifeSync;

/// <summary>Sends an app's React pages, which its build puts in wwwroot, and protects everything that the app sends.</summary>
public static class ReactPages
{
    /// <summary>Handles each request in the right order, up to the addresses that the app adds after this.</summary>
    public static void UseReactPages(this WebApplication app)
    {
        app.Use((context, next) =>
        {
            var headers = context.Response.Headers;
            headers.XContentTypeOptions = "nosniff";
            headers["Referrer-Policy"] = "same-origin";
            headers.ContentSecurityPolicy =
                "default-src 'none'; script-src 'self'; style-src 'self'; img-src 'self'; connect-src 'self'; base-uri 'none'; frame-ancestors 'none'";
            // Browsers check for a new version of each page, but keep its scripts and styles, whose names change when they
            // do. Answers about a person are never stored.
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
        app.UseFileServer();
        app.UseRouting(); // After the files, so that the fallbacks below only get what isn't a file.
        app.UseAuthentication();
        app.UseAuthorization();
    }

    /// <summary>Answers with the React app at these addresses, and with "not found" at any that nothing else handles.</summary>
    /// <param name="app">The app.</param>
    /// <param name="addresses">The addresses of the React app's pages, apart from "/". The same as in its routes.tsx.</param>
    public static void MapReactPages(this WebApplication app, params string[] addresses)
    {
        foreach (var address in addresses)
        {
            app.MapGet(address, SendReactAppAsync);
        }

        // For any other address, the React app shows its "page not found" page. Without a pattern, this would leave out
        // addresses with a dot, such as "/soup.html", and people would see an empty page.
        app.MapFallback("/{*path}", context =>
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return SendReactAppAsync(context);
        });
        app.MapFallback("/api/{*path}", () => Results.NotFound());

        Task SendReactAppAsync(HttpContext context)
        {
            context.Response.ContentType = "text/html; charset=utf-8";
            return context.Response.SendFileAsync(app.Environment.WebRootFileProvider.GetFileInfo("index.html"));
        }
    }
}
