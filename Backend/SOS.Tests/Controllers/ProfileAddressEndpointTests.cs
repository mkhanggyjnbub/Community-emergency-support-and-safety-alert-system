using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.OData;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;
using SOS.API.Configurations;
using SOS.API.Controllers;
using SOS.BLL.Services.Interfaces;

namespace SOS.Tests.Controllers;

[TestClass]
[TestCategory("Integration")]
public sealed class ProfileAddressEndpointTests
{
    [TestMethod]
    public async Task AddressOptions_ReturnsWebCompatibleEnvelopeFromPackagedJson()
    {
        // Exercise routing and MVC serialization without a database or external services.
        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddAuthentication();
        builder.Services.AddAuthorization();
        builder.Services.AddSingleton(ProfileAddressConfiguration.Load(AppContext.BaseDirectory));
        builder.Services.AddSingleton(Mock.Of<IProfileService>(MockBehavior.Strict));
        builder.Services.AddControllers().AddApplicationPart(typeof(ProfileController).Assembly)
            .AddOData(options => options.Select().Filter().OrderBy().SetMaxTop(100).Count().Expand());
        await using var app = builder.Build();
        app.Use((context, next) =>
        {
            context.User = new ClaimsPrincipal(new ClaimsIdentity([], "Test"));
            return next(context);
        });
        app.UseAuthorization();
        app.MapControllers();
        await app.StartAsync();
        try
        {
            using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
            using var response = await client.GetAsync("/api/profile/address-options");
            response.EnsureSuccessStatusCode();
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            Assert.IsTrue(json.RootElement.GetProperty("success").GetBoolean());
            var provinces = json.RootElement.GetProperty("data");
            Assert.AreEqual(34, provinces.GetArrayLength());
            var vinhLong = provinces.EnumerateArray().Single(p => p.GetProperty("name").GetString() == "Vĩnh Long");
            Assert.IsTrue(vinhLong.GetProperty("wards").EnumerateArray().Any(w => w.GetString() == "Trà Ôn"));
        }
        finally { await app.StopAsync(); }
    }
}
