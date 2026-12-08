using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SOS.DAL.Database;
using SOS.DAL.Entities;

namespace SOS.Tests.ExternalServices;

[TestClass]
public sealed class AuthTokenConfigurationTests
{
    [TestMethod]
    [TestCategory("UT354-01")]
    public void UT354_01_AuthTokenAndLoginDeviceMapping_TokenModelUsesExistingSchemaAndProtectsSingleUse_TokenModelUsesExistingSchemaAndProtectsSingleUse()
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

    [TestMethod]
    [TestCategory("UT355-01")]
    public void UT355_01_EvidenceAccessAuditMapping_EvidenceAccessAuditModelTracksRequestAndGrantDependencies_EvidenceAccessAuditModelTracksRequestAndGrantDependencies()
    {
        using var context = new SosDbContext(new DbContextOptionsBuilder<SosDbContext>()
            .UseNpgsql("Host=localhost;Database=model_validation", options => options.UseNetTopologySuite()).Options);
        var audit = context.Model.FindEntityType(typeof(EvidenceAccessAuditLog))!;
        var foreignKeys = audit.GetForeignKeys().ToArray();

        Assert.IsTrue(foreignKeys.Any(key => key.PrincipalEntityType.ClrType == typeof(EvidenceAccessRequest)
            && key.Properties.Single().Name == nameof(EvidenceAccessAuditLog.EvidenceAccessRequestId)));
        Assert.IsTrue(foreignKeys.Any(key => key.PrincipalEntityType.ClrType == typeof(EvidenceAccessGrant)
            && key.Properties.Single().Name == nameof(EvidenceAccessAuditLog.EvidenceAccessGrantId)));
    }
}
