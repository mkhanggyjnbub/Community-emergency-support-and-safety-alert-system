using System.Net;
using Microsoft.AspNetCore.HttpOverrides;

namespace SOS.API.Configurations;

public static class ReverseProxyConfiguration
{
    public static void Configure(ForwardedHeadersOptions options, IConfiguration configuration)
    {
        options.ForwardedHeaders = ForwardedHeaders.None;
        if (!configuration.GetValue<bool>("ReverseProxy:Enabled")) return;
        var proxies = configuration.GetSection("ReverseProxy:KnownProxies").Get<string[]>() ?? [];
        if (proxies.Length == 0)
            throw new InvalidOperationException("ReverseProxy:KnownProxies must contain the actual proxy IP addresses.");
        options.KnownProxies.Clear();
        options.KnownIPNetworks.Clear();
        foreach (var proxy in proxies)
        {
            if (!IPAddress.TryParse(proxy, out var address))
                throw new InvalidOperationException("ReverseProxy:KnownProxies contains an invalid IP address.");
            options.KnownProxies.Add(address);
        }
        options.ForwardLimit = 1;
        options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    }
}
