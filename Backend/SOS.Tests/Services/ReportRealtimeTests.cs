using Microsoft.EntityFrameworkCore;
using Moq;
using SOS.API.Hubs;
using SOS.BLL.Services.Interfaces;
using SOS.DAL.Database;
using SOS.DAL.Entities;
namespace SOS.Tests.Services;
[TestClass]
public sealed class ReportRealtimeTests
{
    private static SosDbContext Context() => new(new DbContextOptionsBuilder<SosDbContext>()
        .UseNpgsql("Host=localhost;Database=unused;Username=unused;Password=unused", o => o.UseNetTopologySuite()).Options);
    [TestMethod]
    [TestCategory("UT196-01")]
    public async Task UT196_01_ReportChangeBuffer_MultipleReportsPublishOnlyAfterCommit_MultipleReportsPublishOnlyAfterCommit()
    {
        using var db = Context();
        var publisher = new Mock<IReportRealtimePublisher>();
        var buffer = new ReportChangeBuffer(publisher.Object);
        db.Reports.Add(new Report { ReportId = Guid.NewGuid(), Status = "pending" });
        db.Reports.Add(new Report { ReportId = Guid.NewGuid(), Status = "valid" });
        buffer.Capture(db); await buffer.SavedAsync(true);
        publisher.Verify(p => p.PublishChangedAsync(), Times.Never);
        await buffer.CommittedAsync(); await buffer.CommittedAsync();
        publisher.Verify(p => p.PublishChangedAsync(), Times.Once);
    }
    [TestMethod]
    [TestCategory("UT196-03")]
    public async Task UT196_03_ReportChangeBuffer_RollbackOrSaveFailureDoesNotPublish_RollbackOrSaveFailureDoesNotPublish()
    {
        using var db = Context();
        var publisher = new Mock<IReportRealtimePublisher>();
        var buffer = new ReportChangeBuffer(publisher.Object);
        db.Reports.Add(new Report { ReportId = Guid.NewGuid(), Status = "pending" });
        buffer.Capture(db); buffer.SaveFailed(); await buffer.SavedAsync(false);
        buffer.Capture(db); await buffer.SavedAsync(true); buffer.RolledBack(); await buffer.CommittedAsync();
        publisher.Verify(p => p.PublishChangedAsync(), Times.Never);
    }
    [TestMethod]
    [TestCategory("UT196-04")]
    public async Task UT196_04_ReportChangeBuffer_StatusChangeTriggersRefresh_StatusChangeTriggersRefresh()
    {
        using var db = Context();
        var publisher = new Mock<IReportRealtimePublisher>();
        var buffer = new ReportChangeBuffer(publisher.Object);
        var report = new Report { ReportId = Guid.NewGuid(), Status = "pending" };
        db.Reports.Attach(report); report.Status = "valid";
        buffer.Capture(db); await buffer.SavedAsync(false);
        publisher.Verify(p => p.PublishChangedAsync(), Times.Once);
    }
    [TestMethod]
    [TestCategory("UT196-02")]
    public async Task UT196_02_ReportChangeBuffer_PenaltyNotificationIsPrivateAndWaitsForCommit_PenaltyNotificationIsPrivateAndWaitsForCommit()
    {
        using var db = Context();
        var realtime = new Mock<INotificationRealtimePublisher>();
        var publisher = new Mock<IReportRealtimePublisher>();
        var buffer = new ReportChangeBuffer(publisher.Object, realtime.Object);
        var userId = Guid.NewGuid();
        db.Notifications.Add(new Notification {
            NotificationId = Guid.NewGuid(), NotificationType = "report_penalty", Title = "Community standards violation",
            Content = "Penalty: 10 credibility points deducted.", CreatedAt = DateTime.UtcNow,
            NotificationRecipients = [new NotificationRecipient { RecipientId = Guid.NewGuid(), AppUserId = userId, DeliveryStatus = "pending" }]
        });
        buffer.Capture(db); await buffer.SavedAsync(true);
        realtime.Verify(p => p.PublishToUserAsync(It.IsAny<Guid>(), It.IsAny<SOS.BLL.DTOs.Notifications.NotificationResponse>(), It.IsAny<CancellationToken>()), Times.Never);
        await buffer.CommittedAsync(); await buffer.CommittedAsync();
        realtime.Verify(p => p.PublishToUserAsync(userId,
            It.Is<SOS.BLL.DTOs.Notifications.NotificationResponse>(n => n.SenderName == "System" && n.Summary.Contains("10")), It.IsAny<CancellationToken>()), Times.Once);
        realtime.Verify(p => p.PublishToStaffAsync(It.IsAny<Guid>(), It.IsAny<SOS.BLL.DTOs.Notifications.NotificationResponse>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
