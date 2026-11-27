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
            CreatedAt = IssuedAt, AppliedSuspensionMinutes = 7 * 24 * 60
        };
        var reviewedAt = IssuedAt.AddDays(days).AddHours(hours).AddMinutes(minutes);
        var appeal = EnableAppeal(record);
        appeal.PointRestoreRequests.Add(new PointRestoreRequest { CreatedAt = IssuedAt, Status = "rejected", ReviewedAt = reviewedAt });

        var window = PenaltyAppealSchedule.ToWindow(record);
        Assert.AreEqual(reviewedAt, window!.From);
        Assert.AreEqual(reviewedAt.AddDays(7), window.Until);
        Assert.IsFalse(window.IsEffective(reviewedAt.AddTicks(-1)));
        Assert.IsTrue(window.IsEffective(reviewedAt));
        Assert.IsFalse(window.IsEffective(reviewedAt.AddDays(7)));
    }

    [TestMethod]
    public void PendingAppealSchedulesPermanentSuspensionAndAcceptanceClearsIt()
    {
        var record = new ViolationRecord
        {
            CreatedAt = IssuedAt, AppliedPermanentSuspension = true
        };
        var anchor = EnableAppeal(record);
        Assert.IsNull(PenaltyAppealSchedule.ToWindow(record)!.Until);
        var appeal = new PointRestoreRequest { CreatedAt = IssuedAt, Status = "pending" };
        anchor.PointRestoreRequests.Add(appeal);
        var window = PenaltyAppealSchedule.ToWindow(record)!;
        Assert.AreEqual(IssuedAt.AddDays(7), window.From);
        Assert.IsNull(window.Until);
        appeal.Status = "approved";
        Assert.IsNull(PenaltyAppealSchedule.ToWindow(record));
    }

    [TestMethod]
    public void PendingAppealStartsSevenDaysAfterSubmissionAndLateRejectionDoesNotRestartIt()
    {
        var record = new ViolationRecord { CreatedAt = IssuedAt, AppliedSuspensionMinutes = 1440 };
        var submittedAt = IssuedAt.AddDays(5);
        var appeal = new PointRestoreRequest { CreatedAt = submittedAt, Status = "pending" };
        EnableAppeal(record).PointRestoreRequests.Add(appeal);

        var window = PenaltyAppealSchedule.ToWindow(record)!;
        Assert.AreEqual(IssuedAt.AddDays(12), window.From);
        Assert.AreEqual(window.From.AddDays(1), window.Until);
        Assert.IsFalse(window.IsEffective(window.From.AddTicks(-1)));
        Assert.IsTrue(window.IsEffective(window.From));
        Assert.IsFalse(window.IsEffective(window.Until!.Value));

        appeal.Status = "rejected";
        appeal.ReviewedAt = window.From.AddHours(3);
        Assert.AreEqual(window, PenaltyAppealSchedule.ToWindow(record));

        appeal.ReviewedAt = window.Until.Value.AddDays(2);
        Assert.AreEqual(window, PenaltyAppealSchedule.ToWindow(record));
    }

    [TestMethod]
    public void SeparateWindowsKeepGapOpenAndInvalidateOlderSessions()
    {
        ViolationRecord[] decisions = [
            new ViolationRecord { CreatedAt = IssuedAt.AddDays(-7), AppliedSuspensionMinutes = 1440 },
            new ViolationRecord { CreatedAt = IssuedAt.AddDays(-4), AppliedSuspensionMinutes = 1440 }
        ];
        foreach (var record in decisions) EnableAppeal(record);
        var windows = PenaltyAppealSchedule.Windows(decisions);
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
    private static CredibilityHistory EnableAppeal(ViolationRecord record)
    {
        var anchor = new CredibilityHistory { IdempotencyKey = ViolationRecord.AppealAnchorPrefix + "fixture" };
        record.CredibilityHistories.Add(anchor);
        return anchor;
    }
}
