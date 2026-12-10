using SOS.DAL.Entities;
using SOS.DAL.Repositories.Implementations;

namespace SOS.Tests.Services;

[TestClass]
public sealed class SupporterPointSuspensionTests
{
    private static readonly DateTime Now = new(2026, 11, 23, 0, 0, 0, DateTimeKind.Utc);

    [TestMethod]
    [DataRow(29, true, DisplayName = "UT380_01_ApplyAfterDeduction_DeductionDisablesOnlySupporterPrivilegesBelowThirty29True_DeductionDisablesOnlySupporterPrivilegesBelowThirty29True")]
    [DataRow(30, false, DisplayName = "UT380_02_ApplyAfterDeduction_DeductionDisablesOnlySupporterPrivilegesBelowThirty30False_DeductionDisablesOnlySupporterPrivilegesBelowThirty30False")]
    [DataRow(31, false, DisplayName = "UT380_03_ApplyAfterDeduction_DeductionDisablesOnlySupporterPrivilegesBelowThirty31False_DeductionDisablesOnlySupporterPrivilegesBelowThirty31False")]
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
    [TestCategory("UT380-04")]
    public void UT380_04_ApplyAfterDeduction_ExistingSuspensionIsPreserved_ExistingSuspensionIsPreserved()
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
