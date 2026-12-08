using Moq;
using System.Reflection;
using Microsoft.EntityFrameworkCore;
using SOS.BLL.DTOs.Reports;
using SOS.BLL.Exceptions;
using SOS.BLL.Services.Implementations;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Interfaces;
using SOS.DAL.Database;
using SOS.DAL.Repositories.Implementations;
using SOS.DAL.Repositories.Models;

namespace SOS.Tests.Services;

[TestClass]
public sealed class ReportRoleAccessTests
{
    [TestMethod]
    [TestCategory("UT376-01")]
    public void UT376_01_SubjectSummaryQuery_AdministratorReviewedQueryIncludesOnlyOwnReportTypesAndBothDecisions_AdministratorReviewedQueryIncludesOnlyOwnReportTypesAndBothDecisions()
    {
        using var db = new SosDbContext(new DbContextOptionsBuilder<SosDbContext>()
            .UseNpgsql("Host=localhost;Database=unused;Username=unused;Password=unused", o => o.UseNetTopologySuite()).Options);
        var access = new Mock<IReportAccessContext>(); access.SetupGet(a => a.StaffRole).Returns("Administrator");
        var repository = new ReportRepository(db, access.Object);
        var method = typeof(ReportRepository).GetMethod("SubjectSummaryQuery", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var query = (IQueryable<ReportSubjectData>)method.Invoke(repository, new object?[] { null, null, "reviewed" })!;
        var sql = query.ToQueryString();
        StringAssert.Contains(sql, "comment_id IS NOT NULL");
        Assert.IsFalse(sql.Contains("reported_app_user_id IS NOT NULL"));
        StringAssert.Contains(sql, "'valid'");
        StringAssert.Contains(sql, "'invalid'");
        Assert.IsFalse(sql.Contains(">= 10"));
    }

    [TestMethod]
    [DataRow("Dispatcher", "sos_request_id", DisplayName = "UT376_03_SubjectSummaryQuery_Request_Id")]
    [DataRow("Dispatcher", "reported_app_user_id", DisplayName = "UT376_02_SubjectSummaryQuery_App_UserId")]
    [DataRow("MapModerator", "checkpoint_id", DisplayName = "UT376_04_SubjectSummaryQuery_SubjectCountsAreScopedInSqlBeforeGroupingMapModeratorCheckpointId_SubjectCountsAreScopedInSqlBeforeGrouping")]
    public void SubjectCountsAreScopedInSqlBeforeGrouping(string role, string column)
    {
        using var db = new SosDbContext(new DbContextOptionsBuilder<SosDbContext>()
            .UseNpgsql("Host=localhost;Database=unused;Username=unused;Password=unused", o => o.UseNetTopologySuite()).Options);
        var access = new Mock<IReportAccessContext>(); access.SetupGet(a => a.StaffRole).Returns(role);
        var repository = new ReportRepository(db, access.Object);
        var method = typeof(ReportRepository).GetMethod("SubjectSummaryQuery", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var query = (IQueryable<ReportSubjectData>)method.Invoke(repository, new object?[] { null, null, "active" })!;
        var sql = query.ToQueryString();
        StringAssert.Contains(sql, column + " IS NOT NULL");
        StringAssert.Contains(sql, "comment_id IS NULL");
        StringAssert.Contains(sql, "GROUP BY");
    }

    [TestMethod]
    [DataRow("Administrator", "checkpoint", DisplayName = "UT301_22_UpdateStatusAsync_ReviewOutsideRoleIsRejectedBeforeWritingAdministratorCheckpoint_ReviewOutsideRoleIsRejectedBeforeWriting")]
    [DataRow("Administrator", "sos", DisplayName = "UT301_23_UpdateStatusAsync_ReviewOutsideRoleIsRejectedBeforeWritingAdministratorSos_ReviewOutsideRoleIsRejectedBeforeWriting")]
    [DataRow("Administrator", "app_user", DisplayName = "UT301_21_UpdateStatusAsync_ReviewOutsideRoleIsRejectedBeforeWritingAdministratorAppUser_ReviewOutsideRoleIsRejectedBeforeWriting")]
    [DataRow("Administrator", "staff", DisplayName = "UT301_24_UpdateStatusAsync_ReviewOutsideRoleIsRejectedBeforeWritingAdministratorStaff_ReviewOutsideRoleIsRejectedBeforeWriting")]
    [DataRow("Dispatcher", "comment", DisplayName = "UT301_25_UpdateStatusAsync_ReviewOutsideRoleIsRejectedBeforeWritingDispatcherComment_ReviewOutsideRoleIsRejectedBeforeWriting")]
    [DataRow("MapModerator", "comment", DisplayName = "UT301_26_UpdateStatusAsync_ReviewOutsideRoleIsRejectedBeforeWritingMapModeratorComment_ReviewOutsideRoleIsRejectedBeforeWriting")]
    public async Task ReviewOutsideRoleIsRejectedBeforeWriting(string role, string type)
    {
        var id = Guid.NewGuid();
        var report = new Report { ReportId = id, CheckpointId = type == "checkpoint" ? Guid.NewGuid() : null,
            SosRequestId = type == "sos" ? Guid.NewGuid() : null, CommentId = type == "comment" ? Guid.NewGuid() : null,
            ReportedAppUserId = type == "app_user" ? Guid.NewGuid() : null, ReportedStaffId = type == "staff" ? Guid.NewGuid() : null };
        var reports = new Mock<IReportRepository>();
        reports.Setup(r => r.GetDetailAsync(id, It.IsAny<CancellationToken>())).ReturnsAsync(report);
        var access = new Mock<IReportAccessContext>(); access.SetupGet(a => a.StaffRole).Returns(role);
        var service = new ReportService(reports.Object, Mock.Of<ICommentRepository>(), TimeProvider.System,
            Mock.Of<IUserRepository>(), access: access.Object);
        await Assert.ThrowsExactlyAsync<ForbiddenException>(() => service.UpdateStatusAsync(id, Guid.NewGuid(),
            new UpdateReportStatusRequest("reviewing", "pending"), default));
        reports.Verify(r => r.UpdateStatusAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<string>(),
            It.IsAny<DateTime?>(), It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
