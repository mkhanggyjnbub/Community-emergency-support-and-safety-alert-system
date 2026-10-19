using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SOS.DAL.Database;
using SOS.DAL.Entities;

namespace SOS.Tests.ExternalServices;

[TestClass]
public sealed class AuthTokenConfigurationTests
{
    [TestMethod]
    public void TokenModel_UsesExistingSchemaAndProtectsSingleUse()
    {
        using var context = new SosDbContext(new DbContextOptionsBuilder<SosDbContext>()
            .UseNpgsql("Host=localhost;Database=model_validation", options => options.UseNetTopologySuite()).Options);
        var entity = context.Model.FindEntityType(typeof(AuthToken))!;
        Assert.IsNull(entity.FindProperty("SessionId"));
        Assert.IsTrue(entity.FindProperty(nameof(AuthToken.AttemptCount))!.IsConcurrencyToken);
        var device = context.Model.FindEntityType(typeof(LoginDevice))!;
        Assert.IsTrue(device.FindProperty(nameof(LoginDevice.RefreshTokenHash))!.IsConcurrencyToken);
        Assert.IsTrue(device.FindProperty(nameof(LoginDevice.RevokedAt))!.IsConcurrencyToken);
        Assert.IsTrue(entity.FindProperty(nameof(AuthToken.UsedAt))!.IsConcurrencyToken);
    }
}
