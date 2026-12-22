using LoginServer.Hosting;
using Microsoft.Extensions.Options;
using OpenIddict.Abstractions;

namespace LoginServer.OpenId;

/// <summary>Creates or updates the configured apps. Apps removed from configuration are left in the database.</summary>
public class ClientSeeder(IOpenIddictApplicationManager applications, IOptions<LoginServerOptions> options)
{
    public async Task SeedAsync()
    {
        foreach (var client in options.Value.Clients)
        {
            var descriptor = client.ToDescriptor();
            if (await applications.FindByClientIdAsync(client.ClientId) is { } existing)
            {
                await applications.UpdateAsync(existing, descriptor);
            }
            else
            {
                await applications.CreateAsync(descriptor);
            }
        }
    }
}
