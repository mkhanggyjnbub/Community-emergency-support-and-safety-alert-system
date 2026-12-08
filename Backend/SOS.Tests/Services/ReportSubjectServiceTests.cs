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
    [TestCategory("UT298-01")]
    public async Task UT298_01_GetSubjectsAsync_SubjectsApprovedViewUsesValidReportsWithoutActiveThreshold_SubjectsApprovedViewUsesValidReportsWithoutActiveThreshold()
    {
        reports.Setup(r => r.GetSubjectsAsync(null, null, 1, 20, It.IsAny<CancellationToken>(), "valid"))
            .ReturnsAsync(((IReadOnlyList<ReportSubjectData>)new[] { new ReportSubjectData { ReportCount = 1 } }, 1));
        var result = await Service().GetSubjectsAsync(new(View: "valid"), default);
        Assert.AreEqual(1, result.Items.Single().ReportCount);
        await Assert.ThrowsExactlyAsync<ArgumentException>(() => Service().GetSubjectsAsync(new(View: "unknown"), default));
    }
    [TestMethod]
    [TestCategory("UT298-02")]
    public async Task UT298_02_GetSubjectsAsync_SubjectsPreservesRepositoryRankingAndRoleAndNormalizesSearch_SubjectsPreservesRepositoryRankingAndRoleAndNormalizesSearch()
    {
        var id = Guid.NewGuid();
        reports.Setup(r => r.GetSubjectsAsync("test", "Supporter", 1, 20, It.IsAny<CancellationToken>(), "active"))
            .ReturnsAsync(((IReadOnlyList<ReportSubjectData>)new[] { new ReportSubjectData { SubjectId = id, AccountType = "user", Role = "Supporter", FullName = "Tên từ DB", ReportCount = 5, PendingCount = 3, ReviewingCount = 2 } }, 1));
        var result = await Service().GetSubjectsAsync(new(" TEST ", "Supporter"), default);
        Assert.AreEqual(5, result.Items.Single().ReportCount); Assert.AreEqual("Tên từ DB", result.Items.Single().FullName);
        Assert.AreEqual("Supporter", result.Items.Single().Role);
    }
    [TestMethod]
    [DataRow(0, 20, DisplayName = "UT298_03_GetSubjectsAsync_SubjectsRejectsInvalidPaging020_SubjectsRejectsInvalidPaging")]
    [DataRow(1, 101, DisplayName = "UT298_04_GetSubjectsAsync_SubjectsRejectsInvalidPaging1101_SubjectsRejectsInvalidPaging")]
    public async Task Subjects_RejectsInvalidPaging(int page, int size)
    {
        await Assert.ThrowsExactlyAsync<ArgumentException>(() => Service().GetSubjectsAsync(new(Page: page, PageSize: size), default));
        reports.VerifyNoOtherCalls();
    }
    [TestMethod]
    [TestCategory("UT297-01")]
    public async Task UT297_01_GetSubjectReportsAsync_DrilldownDefaultsToOnlyPendingAndReviewing_DrilldownDefaultsToOnlyPendingAndReviewing()
    {
        var id = Guid.NewGuid();
        reports.Setup(r => r.GetSubjectReportsAsync("user", id, "active", 1, 20, It.IsAny<CancellationToken>()))
            .ReturnsAsync(((IReadOnlyList<ReportListData>)Array.Empty<ReportListData>(), 0));
        var result = await Service().GetSubjectReportsAsync("user", id, new(), default);
        Assert.AreEqual(0, result.TotalCount);
        reports.Verify(r => r.GetSubjectReportsAsync("user", id, "active", 1, 20, It.IsAny<CancellationToken>()), Times.Once);
    }
    [TestMethod]
    [TestCategory("UT297-02")]
    public async Task UT297_02_GetSubjectReportsAsync_DrilldownRejectsAmbiguousUnassignedIdentity_DrilldownRejectsAmbiguousUnassignedIdentity()
    {
        await Assert.ThrowsExactlyAsync<ArgumentException>(() => Service().GetSubjectReportsAsync("unassigned", Guid.NewGuid(), new(), default));
        await Assert.ThrowsExactlyAsync<ArgumentException>(() => Service().GetSubjectReportsAsync("user", Guid.Empty, new(), default));
        reports.VerifyNoOtherCalls();
    }
}
