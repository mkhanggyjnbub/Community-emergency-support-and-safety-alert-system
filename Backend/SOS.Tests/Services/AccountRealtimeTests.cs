using System.Security.Claims;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using SOS.API.Hubs;
using SOS.BLL.DTOs.Realtime;
using SOS.BLL.Services.Interfaces;
using SOS.DAL.Database;
using SOS.DAL.Entities;
using SOS.Shared.Constants;

namespace SOS.Tests.Services;

[TestClass]
public sealed class AccountRealtimeTests
{
    [TestMethod]
    [TestCategory("UT195-01")]
    public async Task UT195_01_PublishSupporterLifecycleChangedAsync_SupporterLifecycleInvalidationTargetsSubjectAndAccountViewers_SupporterLifecycleInvalidationTargetsSubjectAndAccountViewers()
    {
        var subjectUserId = Guid.NewGuid();
        var change = new AccountMetricChangedDto(
            Guid.NewGuid(), subjectUserId, "reinstated", Guid.NewGuid(), DateTime.UtcNow);
        var hub = new Mock<IHubContext<SafetyAlertHub>>();
        var clients = new Mock<IHubClients>();
        var proxy = new Mock<IClientProxy>();
        hub.SetupGet(item => item.Clients).Returns(clients.Object);
        clients.Setup(item => item.Groups(It.Is<IReadOnlyList<string>>(groups =>
                groups.Count == 2 &&
                groups.Contains(SafetyAlertHub.UserGroup(subjectUserId)) &&
                groups.Contains(SafetyAlertHub.AccountViewersGroup))))
            .Returns(proxy.Object);

        object[]? sent = null;
        proxy.Setup(item => item.SendCoreAsync(
                CredibilityRealtimeConstants.SupporterLifecycleChangedEvent,
                It.IsAny<object[]>(), It.IsAny<CancellationToken>()))
            .Callback<string, object[], CancellationToken>((_, args, _) => sent = args)
            .Returns(Task.CompletedTask);

        await new CredibilitySupportRealtimePublisher(hub.Object)
            .PublishSupporterLifecycleChangedAsync(change);

        Assert.IsNotNull(sent);
        Assert.AreSame(change, sent.Single());
        clients.Verify(item => item.All, Times.Never);
    }

    [TestMethod]
    [TestCategory("UT192-01")]
    public async Task UT192_01_Capture_RegistrationChangesNotifyOnlyApplicantAfterCommit_RegistrationChangesNotifyOnlyApplicantAfterCommit()
    {
        using var db = Context();
        var publisher = new Mock<IAccountRealtimePublisher>();
        var buffer = new AccountChangeBuffer(publisher.Object);
        var applicant = Guid.NewGuid();
        db.Set<SupporterRegistration>().Add(new SupporterRegistration { RegistrationId = Guid.NewGuid(), AppUserId = applicant, Status = "pending" });
        buffer.Capture(db); await buffer.SavedAsync(true);
        publisher.Verify(p => p.PublishRegistrationChangedAsync(It.IsAny<Guid>()), Times.Never);
        await buffer.CommittedAsync();
        publisher.Verify(p => p.PublishRegistrationChangedAsync(applicant), Times.Once);
        buffer.Capture(db); await buffer.SavedAsync(true); buffer.RolledBack(); await buffer.CommittedAsync();
        publisher.Verify(p => p.PublishRegistrationChangedAsync(applicant), Times.Once);
    }

    private static SosDbContext Context() => new(new DbContextOptionsBuilder<SosDbContext>()
        .UseNpgsql("Host=localhost;Database=unused;Username=unused;Password=unused", o => o.UseNetTopologySuite()).Options);

    [TestMethod]
    [TestCategory("UT193-02")]
    public async Task UT193_02_PublishChangedAsync_PublisherTargetsOnlyAccountStaffAndContainsNoAccountData_PublisherTargetsOnlyAccountStaffAndContainsNoAccountData()
    {
        var hub = new Mock<IHubContext<SafetyAlertHub>>();
        var clients = new Mock<IHubClients>();
        var proxy = new Mock<IClientProxy>();
        hub.SetupGet(h => h.Clients).Returns(clients.Object);
        clients.Setup(c => c.Group(SafetyAlertHub.AccountManagersGroup)).Returns(proxy.Object);
        object[]? sent = null;
        proxy.Setup(p => p.SendCoreAsync("AccountChanged", It.IsAny<object[]>(), It.IsAny<CancellationToken>()))
            .Callback<string, object[], CancellationToken>((_, args, _) => sent = args).Returns(Task.CompletedTask);
        await new AccountRealtimePublisher(hub.Object, NullLogger<AccountRealtimePublisher>.Instance).PublishChangedAsync("user");
        Assert.IsNotNull(sent);
        Assert.AreEqual("{\"accountType\":\"user\"}", System.Text.Json.JsonSerializer.Serialize(sent.Single()));
        clients.Verify(c => c.Group(SafetyAlertHub.AccountManagersGroup), Times.Once);
    }

    [TestMethod]
    [TestCategory("UT194-01")]
    public async Task UT194_01_PublishRegistrationChangedAsync_RegistrationInvalidationTargetsApplicantAndDispatcherGroupWithoutPersonalData_RegistrationInvalidationTargetsApplicantAndDispatcherGroupWithoutPersonalData()
    {
        var applicant = Guid.NewGuid();
        var hub = new Mock<IHubContext<SafetyAlertHub>>(); var clients = new Mock<IHubClients>();
        var proxy = new Mock<IClientProxy>(); hub.SetupGet(h => h.Clients).Returns(clients.Object);
        clients.Setup(c => c.Groups(It.Is<IReadOnlyList<string>>(g => g.Count == 2 && g.Contains(SafetyAlertHub.UserGroup(applicant)) && g.Contains(SafetyAlertHub.SupporterDispatchersGroup)))).Returns(proxy.Object);
        object[]? sent = null;
        proxy.Setup(p => p.SendCoreAsync("SupporterRegistrationChanged", It.IsAny<object[]>(), It.IsAny<CancellationToken>()))
            .Callback<string, object[], CancellationToken>((_, args, _) => sent = args).Returns(Task.CompletedTask);
        await new AccountRealtimePublisher(hub.Object, NullLogger<AccountRealtimePublisher>.Instance).PublishRegistrationChangedAsync(applicant);
        Assert.IsNotNull(sent); Assert.AreEqual("{}", System.Text.Json.JsonSerializer.Serialize(sent.Single()));
        clients.Verify(c => c.All, Times.Never);
    }

    [TestMethod]
    [TestCategory("UT193-01")]
    public async Task UT193_01_PublishChangedAsync_DeliveryFailureDoesNotFailTheCommittedOperation_DeliveryFailureDoesNotFailTheCommittedOperation()
    {
        var hub = new Mock<IHubContext<SafetyAlertHub>>();
        hub.SetupGet(h => h.Clients).Throws(new InvalidOperationException("Unavailable"));
        await new AccountRealtimePublisher(hub.Object, NullLogger<AccountRealtimePublisher>.Instance).PublishChangedAsync("staff");
    }

    [TestMethod]
    [TestCategory("UT191-01")]
    public async Task UT191_01_Capture_AccountAndEkycChangesAreCoalescedAndWaitUntilCommit_AccountAndEkycChangesAreCoalescedAndWaitUntilCommit()
    {
        using var db = Context();
        var publisher = new Mock<IAccountRealtimePublisher>();
        var changes = new AccountChangeBuffer(publisher.Object);
        db.AppUsers.Add(new AppUser { AppUserId = Guid.NewGuid(), FullName = "Private name", Email = "private@example.test" });
        db.EkycVerifications.Add(new EkycVerification { VerificationId = Guid.NewGuid(), Status = "approved" });
        db.Staff.Add(new Staff { StaffId = Guid.NewGuid(), FullName = "Private staff", Email = "private-staff@example.test" });
        changes.Capture(db);
        await changes.SavedAsync(true);
        publisher.Verify(p => p.PublishChangedAsync(It.IsAny<string>()), Times.Never);
        await changes.CommittedAsync();
        publisher.Verify(p => p.PublishChangedAsync("user"), Times.Once);
        publisher.Verify(p => p.PublishChangedAsync("staff"), Times.Once);
        await changes.CommittedAsync();
        publisher.Verify(p => p.PublishChangedAsync(It.IsAny<string>()), Times.Exactly(2));
    }

    [TestMethod]
    [TestCategory("UT189-01")]
    public async Task UT189_01_Capture_RollbackAndFailedSaveDoNotPublishChanges_RollbackAndFailedSaveDoNotPublishChanges()
    {
        using var db = Context();
        db.AppUsers.Add(new AppUser { AppUserId = Guid.NewGuid() });
        var publisher = new Mock<IAccountRealtimePublisher>();
        var changes = new AccountChangeBuffer(publisher.Object);
        changes.Capture(db);
        changes.SaveFailed();
        await changes.SavedAsync(false);
        changes.Capture(db);
        await changes.SavedAsync(true);
        changes.RolledBack();
        await changes.CommittedAsync();
        publisher.Verify(p => p.PublishChangedAsync(It.IsAny<string>()), Times.Never);
    }

    [TestMethod]
    [TestCategory("UT190-01")]
    public async Task UT190_01_Capture_ProfileStatusAndRoleChangesPublishButLocationAndCredentialsDoNot_ProfileStatusAndRoleChangesPublishButLocationAndCredentialsDoNot()
    {
        using var db = Context();
        var user = new AppUser { AppUserId = Guid.NewGuid(), FullName = "Before", Status = "active", UserType = "Customer" };
        db.Attach(user);
        var publisher = new Mock<IAccountRealtimePublisher>();
        var changes = new AccountChangeBuffer(publisher.Object);
        user.FullName = "After"; user.Status = "suspended"; user.UserType = "Supporter";
        changes.Capture(db); await changes.SavedAsync(false);
        publisher.Verify(p => p.PublishChangedAsync("user"), Times.Once);
        db.ChangeTracker.AcceptAllChanges();
        user.PasswordHash = "not-logged"; user.SupportLocationCapturedAt = DateTime.UtcNow;
        changes.Capture(db); await changes.SavedAsync(false);
        publisher.Verify(p => p.PublishChangedAsync("user"), Times.Once);
    }

    [TestMethod]
    [DataRow("STAFF", "Administrator", true, DisplayName = "UT197_01_CanViewAccounts_OnlyAuthorizedStaffJoinAccountGroupSTAFFAdministratorTrue_OnlyAuthorizedStaffJoinAccountGroupSTAFFAdministratorTrue")]
    [DataRow("STAFF", "Dispatcher", true, DisplayName = "UT197_02_CanViewAccounts_OnlyAuthorizedStaffJoinAccountGroupSTAFFDispatcherTrue_OnlyAuthorizedStaffJoinAccountGroupSTAFFDispatcherTrue")]
    [DataRow("STAFF", "MapModerator", true, DisplayName = "UT197_03_CanViewAccounts_OnlyAuthorizedStaffJoinAccountGroupSTAFFMapModeratorTrue_OnlyAuthorizedStaffJoinAccountGroupSTAFFMapModeratorTrue")]
    [DataRow("USER", "Customer", false, DisplayName = "UT197_05_CanViewAccounts_OnlyAuthorizedStaffJoinAccountGroupUSERCustomerFalse_OnlyAuthorizedStaffJoinAccountGroupUSERCustomerFalse")]
    [DataRow("USER", "Supporter", false, DisplayName = "UT197_06_CanViewAccounts_OnlyAuthorizedStaffJoinAccountGroupUSERSupporterFalse_OnlyAuthorizedStaffJoinAccountGroupUSERSupporterFalse")]
    [DataRow("USER", "Administrator", false, DisplayName = "UT197_04_CanViewAccounts_OnlyAuthorizedStaffJoinAccountGroupUSERAdministratorFalse_OnlyAuthorizedStaffJoinAccountGroupUSERAdministratorFalse")]
    public void OnlyAuthorizedStaffJoinAccountGroup(string loginType, string role, bool expected)
    {
        var principal = new ClaimsPrincipal(new ClaimsIdentity([
            new Claim(AuthConstants.LoginTypeClaim, loginType), new Claim(ClaimTypes.Role, role)
        ], "test"));
        Assert.AreEqual(expected, SafetyAlertHub.CanViewAccounts(principal));
    }
}
