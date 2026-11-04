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
    public async Task Reporter_ProfilePreservesDbValuesAndUsesEkycVerification()
    {
        var id = Guid.NewGuid();
        reports.Setup(r => r.GetParticipantAsync(id, "reporter", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ReportParticipantData(Guid.NewGuid(), "user", "Nguyễn Minh Anh", null, "Customer", "Vĩnh Long - Trà Ôn", true, "active"));
        var p = await Service().GetParticipantProfileAsync(id, "reporter", default);
        Assert.AreEqual("Nguyễn Minh Anh", p.FullName); Assert.AreEqual("Vĩnh Long - Trà Ôn", p.Address);
        Assert.AreEqual("User", p.Role); Assert.IsTrue(p.IsVerified); Assert.AreEqual("Active", p.Status);
    }
    [TestMethod]
    public async Task Reviewer_ProfileUsesStaffRoleAndDoesNotInventEkyc()
    {
        var id = Guid.NewGuid();
        reports.Setup(r => r.GetParticipantAsync(id, "reviewer", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ReportParticipantData(Guid.NewGuid(), "staff", "Staff", null, "MapModerator", null, null, "suspended"));
        var p = await Service().GetParticipantProfileAsync(id, "reviewer", default);
        Assert.AreEqual("staff", p.AccountType); Assert.AreEqual("MapModerator", p.Role);
        Assert.IsNull(p.IsVerified); Assert.AreEqual("Suspended", p.Status);
    }
    [TestMethod]
    public async Task MissingReviewerOrReport_ReturnsUnavailable()
    {
        await Assert.ThrowsExactlyAsync<KeyNotFoundException>(() => Service().GetParticipantProfileAsync(Guid.NewGuid(), "reviewer", default));
    }
    [TestMethod]
    public async Task InvalidParticipantCannotQueryArbitraryAccounts()
    {
        await Assert.ThrowsExactlyAsync<ArgumentException>(() => Service().GetParticipantProfileAsync(Guid.NewGuid(), "other", default));
        reports.VerifyNoOtherCalls();
    }
}
