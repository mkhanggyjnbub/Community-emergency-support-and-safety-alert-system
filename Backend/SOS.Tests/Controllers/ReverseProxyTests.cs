using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.AspNetCore.HttpsPolicy;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SOS.API.Configurations;

namespace SOS.Tests.Controllers;

[TestClass]
public sealed class ReverseProxyTests
{
    private static IConfiguration Configuration(bool enabled, string? proxy = null) =>
        new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ReverseProxy:Enabled"] = enabled.ToString(),
            ["ReverseProxy:KnownProxies:0"] = proxy
        }.Where(x => x.Value != null)).Build();

    [TestMethod]
    [TestCategory("UT163-02")]
    public void UT163_02_Configure_EnabledProxyRequiresExplicitValidAddresses_EnabledProxyRequiresExplicitValidAddresses()
    {
        Assert.ThrowsExactly<InvalidOperationException>(() =>
            ReverseProxyConfiguration.Configure(new(), Configuration(true)));
        Assert.ThrowsExactly<InvalidOperationException>(() =>
            ReverseProxyConfiguration.Configure(new(), Configuration(true, "*")));
    }

    [TestMethod]
    [TestCategory("UT163-03")]
    public async Task UT163_03_Configure_OnlyConfiguredProxyCanSetHttpsAndClientAddress_OnlyConfiguredProxyCanSetHttpsAndClientAddress()
    {
        using var services = new ServiceCollection().AddLogging().AddOptions().BuildServiceProvider();
        var options = new ForwardedHeadersOptions();
        ReverseProxyConfiguration.Configure(options, Configuration(true, "192.0.2.10"));
        foreach (var trusted in new[] { true, false })
        {
            var app = new ApplicationBuilder(services);
            app.UseForwardedHeaders(options);
            app.Use(next => new HttpsRedirectionMiddleware(next,
                Options.Create(new HttpsRedirectionOptions { HttpsPort = 443 }),
                Configuration(false), services.GetRequiredService<ILoggerFactory>()).Invoke);
            app.Run(context => { context.Response.StatusCode = 204; return Task.CompletedTask; });
            var context = new DefaultHttpContext { RequestServices = services };
            context.Request.Scheme = "http";
            context.Request.Host = new HostString("api.example.com");
            context.Connection.RemoteIpAddress = IPAddress.Parse(trusted ? "192.0.2.10" : "192.0.2.11");
            context.Request.Headers["X-Forwarded-Proto"] = "https";
            context.Request.Headers["X-Forwarded-For"] = "198.51.100.20";
            await app.Build()(context);
            Assert.AreEqual(trusted ? "https" : "http", context.Request.Scheme);
            Assert.AreEqual(trusted ? "198.51.100.20" : "192.0.2.11", context.Connection.RemoteIpAddress!.ToString());
            if (trusted) Assert.AreEqual(204, context.Response.StatusCode, "HTTPS proxy must not cause a redirect loop.");
            else Assert.AreEqual(307, context.Response.StatusCode);
        }
    }

    [TestMethod]
    [TestCategory("UT163-01")]
    public void UT163_01_Configure_DisabledDoesNotProcessForwardedHeaders_DisabledDoesNotProcessForwardedHeaders()
    {
        var options = new ForwardedHeadersOptions();
        ReverseProxyConfiguration.Configure(options, Configuration(false));
        Assert.AreEqual(ForwardedHeaders.None, options.ForwardedHeaders);
    }
}
