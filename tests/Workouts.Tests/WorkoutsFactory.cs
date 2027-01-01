using System.Security.Cryptography;
using LifeSync.Tests;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;
using Workouts.Data;

namespace Workouts.Tests;

public class WorkoutsFactory() : DatabaseAppFactory<AppMarker>("Workouts")
{
    private const string LoginServer = "https://login.test/";

    private readonly RsaSecurityKey _key = new(RSA.Create(2048));

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);

        // What the app otherwise asks the login server for.
        var login = new OpenIdConnectConfiguration { Issuer = LoginServer };
        login.SigningKeys.Add(_key);
        builder.ConfigureTestServices(services => services.Configure<JwtBearerOptions>(
            JwtBearerDefaults.AuthenticationScheme, options => options.Configuration = login));
    }

    /// <summary>The same access token as the login server makes for an app that asks this one about a person.</summary>
    /// <param name="personId">Who the token is about.</param>
    /// <param name="change">Makes something about it wrong.</param>
    public string CreateToken(Guid personId, Action<SecurityTokenDescriptor>? change = null)
    {
        var token = new SecurityTokenDescriptor
        {
            TokenType = "at+jwt",
            Issuer = LoginServer,
            Audience = ServiceTokens.Service,
            Expires = DateTime.UtcNow.AddMinutes(15),
            Claims = new Dictionary<string, object> { ["sub"] = personId.ToString(), ["scope"] = ServiceTokens.Service },
            SigningCredentials = new(_key, SecurityAlgorithms.RsaSha256),
        };
        change?.Invoke(token);
        return new JsonWebTokenHandler { SetDefaultTimesOnTokenCreation = false }.CreateToken(token);
    }

    protected override Task SavePersonAsync(IServiceProvider services, Guid id, string username) =>
        services.GetRequiredService<WorkoutsDbContext>().SavePersonAsync(id, username, CancellationToken.None);

    /// <summary>Waits until this many requests are held up by what another one has locked.</summary>
    public async Task WaitForLocksAsync(int requests)
    {
        using var scope = Services.CreateScope(); // Its own connection, because a transaction keeps seeing the same activity.
        var db = scope.ServiceProvider.GetRequiredService<WorkoutsDbContext>();
        for (var tries = 0; tries < 100; tries++)
        {
            var waiting = await db.Database.SqlQuery<int>($"""
                SELECT count(*)::int AS "Value" FROM pg_stat_activity
                WHERE datname = current_database() AND wait_event_type = 'Lock'
                """).SingleAsync(TestContext.Current.CancellationToken);
            if (waiting == requests)
            {
                return;
            }

            await Task.Delay(50, TestContext.Current.CancellationToken);
        }

        Assert.Fail($"There were never {requests} requests waiting.");
    }
}
