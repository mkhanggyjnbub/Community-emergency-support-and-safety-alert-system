using Microsoft.VisualStudio.TestTools.UnitTesting;
using SOS.BLL.Policies.Credibility;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Implementations;

namespace SOS.Tests.Services;

[TestClass]
public sealed class PenaltyAppealScheduleTests
{
    private static readonly DateTime IssuedAt = new(2026, 11, 27, 1, 0, 0, DateTimeKind.Utc);

    [TestMethod]
    [DataRow(0, 2, 30)]
    [DataRow(2, 6, 15)]
    public void RejectedAppeal_RebasesFullOriginalDurationAtReviewTime(int days, int hours, int minutes)
    {
        var record = new ViolationRecord
        {
            AccountSuspensionFrom = IssuedAt.AddDays(7), AppliedSuspensionMinutes = 7 * 24 * 60
        };
        var reviewedAt = IssuedAt.AddDays(days).AddHours(hours).AddMinutes(minutes);
        PenaltyAppealSchedule.RebaseAtRejection(record, reviewedAt);

        var window = PenaltyAppealSchedule.ToWindow(record);
        Assert.AreEqual(reviewedAt, window!.From);
        Assert.AreEqual(reviewedAt.AddDays(7), window.Until);
        Assert.IsFalse(window.IsEffective(reviewedAt.AddTicks(-1)));
        Assert.IsTrue(window.IsEffective(reviewedAt));
        Assert.IsFalse(window.IsEffective(reviewedAt.AddDays(7)));
    }

    [TestMethod]
    public void PendingAndAcceptedAppealsDoNotProduceAccountWindows()
    {
        var record = new ViolationRecord
        {
            AccountSuspensionFrom = IssuedAt.AddDays(7), AppliedPermanentSuspension = true
        };
        Assert.IsNull(PenaltyAppealSchedule.ToWindow(record)!.Until);
        record.AppealSubmittedAt = IssuedAt;
        Assert.IsNull(PenaltyAppealSchedule.ToWindow(record));
        record.AppealDecision = "accepted";
        Assert.IsNull(PenaltyAppealSchedule.ToWindow(record));
    }

    [TestMethod]
    public void SeparateWindowsKeepGapOpenAndInvalidateOlderSessions()
    {
        var windows = PenaltyAppealSchedule.Windows([
            new ViolationRecord { AccountSuspensionFrom = IssuedAt, AppliedSuspensionMinutes = 1440 },
            new ViolationRecord { AccountSuspensionFrom = IssuedAt.AddDays(3), AppliedSuspensionMinutes = 1440 }
        ]);
        Assert.HasCount(2, windows);
        var user = new AppUser { Status = "active", SuspendedFrom = windows[0].From, SuspendedUntil = windows[0].Until };
        Assert.IsFalse(AccountSuspensionState.IsActive(user, IssuedAt));
        Assert.IsTrue(AccountSuspensionState.IsActive(user, IssuedAt.AddDays(2)));
        Assert.IsTrue(AccountSuspensionState.InvalidatesSession(user, IssuedAt.AddDays(-1), IssuedAt.AddDays(2)));
        user.SuspendedFrom = windows[1].From;
        user.SuspendedUntil = windows[1].Until;
        Assert.IsTrue(AccountSuspensionState.IsActive(user, IssuedAt.AddDays(2)));
        Assert.IsFalse(AccountSuspensionState.IsActive(user, IssuedAt.AddDays(3)));
        Assert.IsTrue(AccountSuspensionState.IsActive(user, IssuedAt.AddDays(4)));
    }

    [TestMethod]
    public void LegacyPermanentBanStillBlocksAndOtherAccountStatusIsPreserved()
    {
        var user = new AppUser { Status = "suspended", SuspensionIsPermanent = true };
        Assert.IsTrue(AccountSuspensionState.IsSuspended(user, IssuedAt));
        user.Status = "pending";
        user.SuspensionIsPermanent = false;
        Assert.IsFalse(AccountSuspensionState.IsActive(user, IssuedAt));
    }
}
