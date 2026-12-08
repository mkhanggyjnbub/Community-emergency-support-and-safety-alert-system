using Moq;
using SOS.BLL.Services.Implementations;
using SOS.DAL.Repositories.Interfaces;
using SOS.DAL.Repositories.Models;
namespace SOS.Tests.Services;
[TestClass]
public sealed class ReportParticipantProfileTests
{
    private readonly Mock<IReportRepository> reports = new();
    private ReportService Service() => new(reports.Object, Mock.Of<ICommentRepository>(), TimeProvider.System, Mock.Of<IUserRepository>());
    [TestMethod]
    [TestCategory("UT296-03")]
    public async Task UT296_03_GetParticipantProfileAsync_ReporterProfilePreservesDbValuesAndUsesEkycVerification_ReporterProfilePreservesDbValuesAndUsesEkycVerification()
    {
        var id = Guid.NewGuid();
        reports.Setup(r => r.GetParticipantAsync(id, "reporter", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ReportParticipantData(Guid.NewGuid(), "user", "Nguyễn Minh Anh", null, "Customer", "Vĩnh Long - Trà Ôn", true, "active"));
        var p = await Service().GetParticipantProfileAsync(id, "reporter", default);
        Assert.AreEqual("Nguyễn Minh Anh", p.FullName); Assert.AreEqual("Vĩnh Long - Trà Ôn", p.Address);
        Assert.AreEqual("User", p.Role); Assert.IsTrue(p.IsVerified); Assert.AreEqual("Active", p.Status);
    }
    [TestMethod]
    [TestCategory("UT296-04")]
    public async Task UT296_04_GetParticipantProfileAsync_ReviewerProfileUsesStaffRoleAndDoesNotInventEkyc_ReviewerProfileUsesStaffRoleAndDoesNotInventEkyc()
    {
        var id = Guid.NewGuid();
        reports.Setup(r => r.GetParticipantAsync(id, "reviewer", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ReportParticipantData(Guid.NewGuid(), "staff", "Staff", null, "MapModerator", null, null, "suspended"));
        var p = await Service().GetParticipantProfileAsync(id, "reviewer", default);
        Assert.AreEqual("staff", p.AccountType); Assert.AreEqual("MapModerator", p.Role);
        Assert.IsNull(p.IsVerified); Assert.AreEqual("Suspended", p.Status);
    }
    [TestMethod]
    [TestCategory("UT296-02")]
    public async Task UT296_02_GetParticipantProfileAsync_MissingReviewerOrReportReturnsUnavailable_MissingReviewerOrReportReturnsUnavailable()
    {
        await Assert.ThrowsExactlyAsync<KeyNotFoundException>(() => Service().GetParticipantProfileAsync(Guid.NewGuid(), "reviewer", default));
    }
    [TestMethod]
    [TestCategory("UT296-01")]
    public async Task UT296_01_GetParticipantProfileAsync_InvalidParticipantCannotQueryArbitraryAccounts_InvalidParticipantCannotQueryArbitraryAccounts()
    {
        await Assert.ThrowsExactlyAsync<ArgumentException>(() => Service().GetParticipantProfileAsync(Guid.NewGuid(), "other", default));
        reports.VerifyNoOtherCalls();
    }
}
