using System.Net;
using LifeSync.Tests;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

namespace Calendar.Tests;

/// <summary>Runs the calendar, with a stand-in for the login server and for the workout app.</summary>
public class CalendarFactory : AppFactory<AppMarker>
{
    public const string WorkoutsUrl = "https://workouts.test/";

    public OtherServers Others { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseSetting("Workouts:Url", WorkoutsUrl.TrimEnd('/'));
        builder.ConfigureTestServices(services =>
        {
            services.Configure<OpenIdConnectOptions>(OpenIdConnectDefaults.AuthenticationScheme, options =>
            {
                options.Configuration = new OpenIdConnectConfiguration
                {
                    AuthorizationEndpoint = "https://login.test/connect/authorize",
                    TokenEndpoint = OtherServers.TokenAddress,
                };
                options.BackchannelHttpHandler = Others;
            });
            services.ConfigureHttpClientDefaults(http => http.ConfigurePrimaryHttpMessageHandler(() => Others));
        });
    }

    /// <summary>A new person with these tokens in their cookie.</summary>
    public HttpClient SignedInWith(params (string Name, string Value)[] tokens)
    {
        var properties = new AuthenticationProperties();
        properties.StoreTokens(tokens.Select(token => new AuthenticationToken { Name = token.Name, Value = token.Value }));
        return SignedInWith(properties, new("sub", Guid.CreateVersion7().ToString()), new("preferred_username", "ada"));
    }
}

/// <summary>Answers in place of the other servers, and remembers what they were asked.</summary>
public sealed class OtherServers : HttpMessageHandler
{
    public const string TokenAddress = "https://login.test/connect/token";

    public List<(string Address, string? Token, string Content)> Requests { get; } = [];

    public Func<HttpResponseMessage> Login { get; set; } = null!;

    public Func<HttpResponseMessage> Workouts { get; set; } = null!;

    public static HttpResponseMessage Json(string json, HttpStatusCode status = HttpStatusCode.OK) =>
        new(status) { Content = new StringContent(json, null, "application/json") };

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var address = request.RequestUri!.AbsoluteUri;
        Requests.Add((address, request.Headers.Authorization?.ToString(),
            request.Content is null ? "" : await request.Content.ReadAsStringAsync(cancellationToken)));
        return address == TokenAddress ? Login() : Workouts();
    }
}
