using Moq;
using SOS.BLL.DTOs.Reports;
using SOS.BLL.Services.Implementations;
using SOS.BLL.Services.Interfaces;
using SOS.DAL.Entities;
using SOS.DAL.ExternalServices.Interfaces;
using SOS.DAL.Repositories.Interfaces;
using SOS.DAL.Repositories.Models;
using SOS.DAL.Repositories.Implementations;

namespace SOS.Tests.Services;

[TestClass]
public sealed class ReportPenaltyDeliveryTests
{
    [TestMethod]
    [DataRow("credibility", false, false)]
    [DataRow("support", false, false)]
    [DataRow("ban", false, false)]
    [DataRow("ban", false, true)]
    [DataRow("ban", true, false)]
    public async Task ReviewNotifiesOnceAndEmailsOnlySuspensions(string kind, bool alreadyApplied, bool emailFails)
    {
        var reportId = Guid.NewGuid(); var actor = Guid.NewGuid(); var userId = Guid.NewGuid();
        var now = new DateTime(2026, 11, 16, 7, 30, 0, DateTimeKind.Utc);
        var reports = new Mock<IReportRepository>(); var mail = new Mock<IEmailSender>();
        var realtime = new Mock<INotificationRealtimePublisher>();
        var notice = new Notification { NotificationType = "report_penalty", Title = "Violation", Content = "Confirmed violation",
            NotificationRecipients = [new NotificationRecipient { AppUserId = userId }] };
        var ban = new ReportBanEmailData("user@example.test", "False SOS", "Confirmed after review", reportId, now, now.AddDays(1), false);
        var penalty = new ReportPenaltyData(Guid.NewGuid(), kind == "credibility" ? 10 : 0, 90, alreadyApplied,
            SupportDeductedPoints: kind == "support" ? 5 : 0, SuspensionMinutes: kind == "ban" ? 1440 : 0,
            BanEmail: kind == "ban" ? ban : null, Notice: notice);
        reports.Setup(r => r.ConcludeValidAsync(reportId, actor, "reviewing", null, "Confirmed", It.IsAny<DateTime>(),
            null, null, null, It.IsAny<CancellationToken>())).ReturnsAsync(new ReportStatusWriteResult(ReportStatusWriteOutcome.Updated,
                new Report { ReportId = reportId, Status = "valid", ReviewedByStaffId = actor, ReviewedAt = now }, penalty));
        if (emailFails) mail.Setup(m => m.SendEmailAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException("SMTP unavailable"));
        var service = new ReportService(reports.Object, Mock.Of<ICommentRepository>(), TimeProvider.System, Mock.Of<IUserRepository>(),
            emails: mail.Object, notificationRealtime: realtime.Object);
        var result = await service.UpdateStatusAsync(reportId, actor, new("valid", "reviewing", ReviewNote: "Confirmed"), default);
        Assert.AreEqual("valid", result.Status);
        realtime.Verify(r => r.PublishToUserAsync(userId, It.IsAny<SOS.BLL.DTOs.Notifications.NotificationResponse>(), It.IsAny<CancellationToken>()), alreadyApplied ? Times.Never() : Times.Once());
        mail.Verify(m => m.SendEmailAsync("user@example.test", "Community SOS - Account suspended",
            It.Is<string>(body => body.Contains("16 November 2026 at 14:30:00 (UTC+07:00)") && body.Contains("False SOS") && body.Contains(reportId.ToString())),
            It.IsAny<CancellationToken>()), kind == "ban" && !alreadyApplied ? Times.Once() : Times.Never());
    }

    [TestMethod]
    public void SuspensionNeverShortensExistingBanOrDowngradesPermanentBan()
    {
        var now = DateTime.UtcNow;
        var user = new AppUser { Status = "suspended", SuspendedUntil = now.AddDays(3) };
        PenaltyApplication.ApplySuspension(user, new Penalty { SuspensionMinutes = 60 }, now);
        Assert.AreEqual(now.AddDays(3), user.SuspendedUntil);
        PenaltyApplication.ApplySuspension(user, new Penalty { IsPermanentSuspension = true }, now);
        PenaltyApplication.ApplySuspension(user, new Penalty { SuspensionMinutes = 60 }, now);
        Assert.IsTrue(user.SuspensionIsPermanent); Assert.IsNull(user.SuspendedUntil);
        Assert.AreEqual("suspended", user.Status);
    }

    [TestMethod]
    public void GeneralPenalty_DoesNotRequireSupportPointsForCustomer()
    {
        var applied = PenaltyApplication.CalculateAppliedSupportPointDeduction(
            new AppUser { UserType = "Customer" },
            new Penalty { SupportPointDeduction = 20 },
            currentSupportPoints: 0);

        Assert.AreEqual(0, applied);
    }

    [TestMethod]
    public void GeneralPenalty_DeductsAvailableSupportPointsForSupporter()
    {
        var applied = PenaltyApplication.CalculateAppliedSupportPointDeduction(
            new AppUser { UserType = "Supporter" },
            new Penalty { SupportPointDeduction = 20 },
            currentSupportPoints: 12);

        Assert.AreEqual(12, applied);
    }
}
