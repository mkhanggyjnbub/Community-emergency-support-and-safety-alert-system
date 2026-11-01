using Microsoft.VisualStudio.TestTools.UnitTesting;
using SOS.DAL.Repositories.Implementations;

namespace SOS.Tests.Services;

[TestClass]
public sealed class EvidenceCreationLimitTests
{
    private static readonly DateTime Now = new(2026, 10, 20, 12, 0, 0, DateTimeKind.Utc);

    [TestMethod]
    public void ThirdCreationInTenMinutes_BlocksUntilOldestExpires()
    {
        var recent = new[] { Now.AddMinutes(-1), Now.AddMinutes(-3), Now.AddMinutes(-7) };

        Assert.AreEqual(180, EvidenceRepository.RetryAfterSeconds(recent, Now));
        Assert.IsNull(EvidenceRepository.RetryAfterSeconds(recent, Now.AddMinutes(3)));
    }

    [TestMethod]
    public void TenthCreationInRollingDay_BlocksUntilOldestExpires()
    {
        var recent = Enumerable.Range(1, 10)
            .Select(index => Now.AddHours(-index)).ToArray();

        Assert.AreEqual(14 * 3600, EvidenceRepository.RetryAfterSeconds(recent, Now));
    }

    [TestMethod]
    public void OldOrFewerCreations_DoNotConsumeTheLimit()
    {
        var recent = new[] { Now.AddMinutes(-1), Now.AddMinutes(-2), Now.AddDays(-2) };

        Assert.IsNull(EvidenceRepository.RetryAfterSeconds(recent, Now));
    }
}
