namespace LoginServer.Hosting;

public static class SecurityHeaders
{
    // form-action is left out on purpose: browsers apply it to the redirects after a form post,
    // which would block the trip back to the app once the user signs in.
    private const string PagePolicy =
        "default-src 'none'; style-src 'self'; img-src 'self' data:; base-uri 'none'; frame-ancestors 'none'";

    public static IApplicationBuilder UseSecurityHeaders(this IApplicationBuilder app) =>
        app.Use((context, next) =>
        {
            var headers = context.Response.Headers;
            headers.XContentTypeOptions = "nosniff";
            headers["Referrer-Policy"] = "no-referrer"; // Email links carry secret tokens in the URL.

            // The protocol library may answer with a small self-submitting page, which needs its inline script.
            headers.ContentSecurityPolicy = context.Request.Path.StartsWithSegments("/connect")
                ? "frame-ancestors 'none'"
                : PagePolicy;

            if (context.Request.Path.StartsWithSegments("/account"))
            {
                headers.CacheControl = "no-cache, no-store";
            }

            return next(context);
        });
}
