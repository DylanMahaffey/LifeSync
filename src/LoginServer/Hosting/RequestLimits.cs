using System.Net;
using System.Net.Sockets;
using System.Threading.RateLimiting;

namespace LoginServer.Hosting;

public static class RequestLimits
{
    public static IServiceCollection AddRequestLimits(this IServiceCollection services, LoginServerOptions options) =>
        services.AddRateLimiter(limiter =>
        {
            limiter.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            limiter.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
            {
                var caller = CallerKey(context.Connection.RemoteIpAddress);
                if (HttpMethods.IsPost(context.Request.Method) && context.Request.Path.StartsWithSegments("/account"))
                {
                    return PerMinute($"account:{caller}", options.AccountPostsPerMinute);
                }

                return context.Request.Path.StartsWithSegments("/connect/token")
                    ? PerMinute($"token:{caller}", options.TokenRequestsPerMinute)
                    : RateLimitPartition.GetNoLimiter("unlimited");
            });
        });

    /// <summary>One IPv6 customer usually controls a whole /64, so those addresses count as one caller.</summary>
    public static string CallerKey(IPAddress? address)
    {
        if (address is null)
        {
            return "unknown";
        }

        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }

        return address.AddressFamily == AddressFamily.InterNetworkV6
            ? Convert.ToHexString(address.GetAddressBytes().AsSpan(0, 8))
            : address.ToString();
    }

    private static RateLimitPartition<string> PerMinute(string key, int permits) =>
        RateLimitPartition.GetFixedWindowLimiter(key, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = permits,
            Window = TimeSpan.FromMinutes(1),
        });
}
