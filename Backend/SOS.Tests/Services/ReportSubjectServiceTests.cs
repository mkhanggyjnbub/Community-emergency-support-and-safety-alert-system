using Moq;
using SOS.BLL.DTOs.Reports;
using SOS.BLL.Services.Implementations;
using SOS.DAL.Repositories.Interfaces;
using SOS.DAL.Repositories.Models;
namespace SOS.Tests.Services;
[TestClass]
public sealed class ReportSubjectServiceTests
{
    private readonly Mock<IReportRepository> reports = new();
    private ReportService Service() => new(reports.Object, Mock.Of<ICommentRepository>(), TimeProvider.System, Mock.Of<IUserRepository>());
    [TestMethod]
    public async Task Subjects_ApprovedViewUsesValidReportsWithoutActiveThreshold()
    {
        reports.Setup(r => r.GetSubjectsAsync(null, null, 1, 20, It.IsAny<CancellationToken>(), "valid"))
            .ReturnsAsync(((IReadOnlyList<ReportSubjectData>)new[] { new ReportSubjectData { ReportCount = 1 } }, 1));
        var result = await Service().GetSubjectsAsync(new(View: "valid"), default);
        Assert.AreEqual(1, result.Items.Single().ReportCount);
        await Assert.ThrowsExactlyAsync<ArgumentException>(() => Service().GetSubjectsAsync(new(View: "unknown"), default));
    }
    [TestMethod]
    public async Task Subjects_PreservesRepositoryRankingAndRoleAndNormalizesSearch()
    {
        var id = Guid.NewGuid();
        reports.Setup(r => r.GetSubjectsAsync("test", "Supporter", 1, 20, It.IsAny<CancellationToken>(), "active"))
            .ReturnsAsync(((IReadOnlyList<ReportSubjectData>)new[] { new ReportSubjectData { SubjectId = id, AccountType = "user", Role = "Supporter", FullName = "Tên từ DB", ReportCount = 5, PendingCount = 3, ReviewingCount = 2 } }, 1));
        var result = await Service().GetSubjectsAsync(new(" TEST ", "Supporter"), default);
        Assert.AreEqual(5, result.Items.Single().ReportCount); Assert.AreEqual("Tên từ DB", result.Items.Single().FullName);
        Assert.AreEqual("Supporter", result.Items.Single().Role);
    }
    [TestMethod]
    [DataRow(0, 20)] [DataRow(1, 101)]
    public async Task Subjects_RejectsInvalidPaging(int page, int size)
    {
        await Assert.ThrowsExactlyAsync<ArgumentException>(() => Service().GetSubjectsAsync(new(Page: page, PageSize: size), default));
        reports.VerifyNoOtherCalls();
    }
    [TestMethod]
    public async Task Drilldown_DefaultsToOnlyPendingAndReviewing()
    {
        var id = Guid.NewGuid();
        reports.Setup(r => r.GetSubjectReportsAsync("user", id, "active", 1, 20, It.IsAny<CancellationToken>()))
            .ReturnsAsync(((IReadOnlyList<ReportListData>)Array.Empty<ReportListData>(), 0));
        var result = await Service().GetSubjectReportsAsync("user", id, new(), default);
        Assert.AreEqual(0, result.TotalCount);
        reports.Verify(r => r.GetSubjectReportsAsync("user", id, "active", 1, 20, It.IsAny<CancellationToken>()), Times.Once);
    }
    [TestMethod]
    public async Task Drilldown_RejectsAmbiguousUnassignedIdentity()
    {
        await Assert.ThrowsExactlyAsync<ArgumentException>(() => Service().GetSubjectReportsAsync("unassigned", Guid.NewGuid(), new(), default));
        await Assert.ThrowsExactlyAsync<ArgumentException>(() => Service().GetSubjectReportsAsync("user", Guid.Empty, new(), default));
        reports.VerifyNoOtherCalls();
    }
}
