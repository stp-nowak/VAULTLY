using Microsoft.AspNetCore.HttpOverrides;

namespace Vaultly.Identity.Api.Http;

/// <summary>
/// The reverse proxies in front of the API (the login UI's nginx, the Vite dev server). Their X-Forwarded-For header
/// is trusted, so the client address is the browser's; loopback is trusted by default, anything else must be listed.
/// </summary>
public static class TrustedProxies
{
    public const string SectionName = "ForwardedHeaders";

    public static IServiceCollection AddTrustedProxies(this IServiceCollection services, IConfiguration configuration)
    {
        var networks = configuration.GetSection($"{SectionName}:KnownNetworks").Get<string[]>() ?? [];

        return services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor;
            foreach (var network in networks)
            {
                options.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(network));
            }
        });
    }
}
