using SOS.DAL.Entities;
using SOS.DAL.Repositories.Implementations;

namespace SOS.Tests.Services;

[TestClass]
public sealed class SupporterPointSuspensionTests
{
    private static readonly DateTime Now = new(2026, 11, 23, 0, 0, 0, DateTimeKind.Utc);

    [TestMethod]
    [DataRow(29, true)]
    [DataRow(30, false)]
    [DataRow(31, false)]
    public void DeductionDisablesOnlySupporterPrivilegesBelowThirty(int balance, bool suspended)
    {
        var user = new AppUser { UserType = "Supporter", Status = "active", SupporterStatus = "active", IsAvailableForSupport = true };

        SupporterPointSuspension.ApplyAfterDeduction(user, balance, Now);

        Assert.AreEqual("Supporter", user.UserType);
        Assert.AreEqual("active", user.Status);
        Assert.IsNull(user.SuspendedUntil);
        Assert.AreEqual(suspended ? "suspended" : "active", user.SupporterStatus);
        Assert.AreEqual(suspended ? Now.AddDays(7) : (DateTime?)null, user.SupporterSuspendedUntil);
        Assert.AreEqual(!suspended, user.IsAvailableForSupport);
    }

    [TestMethod]
    public void ExistingSuspensionIsPreserved()
    {
        var user = new AppUser
        {
            UserType = "Supporter", SupporterStatus = "suspended", SupporterSuspendedUntil = Now.AddDays(4)
        };

        SupporterPointSuspension.ApplyAfterDeduction(user, 10, Now);

        Assert.AreEqual(Now.AddDays(4), user.SupporterSuspendedUntil);
        user.SupporterSuspendedUntil = null; // A suspension managed separately from Support Points.
        SupporterPointSuspension.ApplyAfterDeduction(user, 10, Now);
        Assert.IsNull(user.SupporterSuspendedUntil);
    }
}
