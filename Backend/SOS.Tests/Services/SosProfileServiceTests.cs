using System.Reflection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SOS.BLL.DTOs.SosRequests;
using SOS.BLL.Services.Implementations;
using SOS.BLL.Services.Interfaces;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Interfaces;

namespace SOS.Tests.Services;

[TestClass]
public sealed class SosProfileServiceTests
{
    private readonly Guid _viewer = Guid.NewGuid();
    private readonly Guid _sosId = Guid.NewGuid();
    private readonly Guid _notificationId = Guid.NewGuid();
    private readonly AppUser _user = new() { AppUserId = Guid.NewGuid(), FullName = "Nguyễn Minh Ánh", Address = "Phường Tân Phú, Quận 7", UserType = "Supporter", Status = "active", EmailVerifiedAt = DateTime.UtcNow };
    private bool _recipient = true, _visible;
    private DateTime? _expiresAt;
    private Guid? _targetOverride;
    private readonly List<EkycVerification> _verifications = [];

    private SosProfileService Service()
    {
        var users = DispatchProxy.Create<IUserRepository, RepositoryProxy<AppUser>>();
        ((RepositoryProxy<AppUser>)(object)users).Items.Add(_user);
        var ekyc = DispatchProxy.Create<IGenericRepository<EkycVerification>, RepositoryProxy<EkycVerification>>();
        ((RepositoryProxy<EkycVerification>)(object)ekyc).Items = _verifications;
        var requests = Fake<ISosRequestRepository>((method, args) => method.Name == "GetByRequestIdAsync"
            ? Task.FromResult((Guid)args[0]! == _sosId ? new SosRequest { SosRequestId = _sosId, RequesterUserId = _user.AppUserId } : null) : throw new NotSupportedException());
        var notifications = Fake<INotificationRepository>((_, args) => Task.FromResult<NotificationRecipient?>(
            _recipient && (Guid)args[0]! == _notificationId && (Guid)args[1]! == _viewer ? new()
            { Notification = new() { NotificationType = "sos_alert", TargetType = "sos_request", TargetId = _targetOverride ?? _sosId, ExpiresAt = _expiresAt } } : null));
        var sos = Fake<ISosRequestService>((_, _) => Task.FromResult<IReadOnlyList<ActiveSosMapResponse>>(_visible ? [new()
        { SosRequestId = _sosId, RequesterUserId = _user.AppUserId, RequesterName = _user.FullName, Latitude = 10, Longitude = 106, LocationCapturedAt = DateTimeOffset.UtcNow, DangerLevel = "high", Status = "active", TriggeredAt = DateTimeOffset.UtcNow }] : []));
        return new(requests, users, notifications, ekyc, sos);
    }

    [TestMethod]
    public async Task RecipientGetsOriginalDatabaseTextAndEkycOnlyVerification()
    {
        var service = Service();
        var profile = await service.GetAsync(_sosId, _viewer, "USER", "Customer", _notificationId);
        Assert.AreEqual(_user.FullName, profile.FullName);
        Assert.AreEqual(_user.Address, profile.Address);
        Assert.AreEqual("Supporter", profile.Role);
        Assert.IsFalse(profile.IsVerified); // Email verification must not count as eKYC.
        _verifications.Add(new() { AppUserId = _user.AppUserId, Status = "approved" });
        Assert.IsTrue((await service.GetAsync(_sosId, _viewer, "USER", "Customer", _notificationId)).IsVerified);
        Assert.HasCount(7, profile.GetType().GetProperties());
    }

    [TestMethod]
    public async Task UnrelatedAndMismatchedAndExpiredNotificationsCannotExposeProfile()
    {
        _recipient = false;
        await Assert.ThrowsExactlyAsync<KeyNotFoundException>(() => Service().GetAsync(_sosId, _viewer, "USER", "Customer", _notificationId));
        _recipient = true; _targetOverride = Guid.NewGuid();
        await Assert.ThrowsExactlyAsync<KeyNotFoundException>(() => Service().GetAsync(_sosId, _viewer, "USER", "Customer", _notificationId));
        _targetOverride = null; _expiresAt = DateTime.UtcNow.AddSeconds(-1);
        await Assert.ThrowsExactlyAsync<KeyNotFoundException>(() => Service().GetAsync(_sosId, _viewer, "USER", "Customer", _notificationId));
    }

    [TestMethod]
    public async Task MapViewerMustHaveExistingSosVisibility()
    {
        await Assert.ThrowsExactlyAsync<KeyNotFoundException>(() => Service().GetAsync(_sosId, _viewer, "USER", "Customer"));
        _visible = true;
        Assert.AreEqual(_user.AppUserId, (await Service().GetAsync(_sosId, _viewer, "USER", "Supporter")).UserId);
    }

    [TestMethod]
    [DataRow("active", "Active")]
    [DataRow("suspended", "Suspended")]
    [DataRow("inactive", "Inactive")]
    public async Task AccountStatusMapsToDisplayStatus(string stored, string expected)
    {
        _user.Status = stored;
        Assert.AreEqual(expected, (await Service().GetAsync(_sosId, _viewer, "USER", "Customer", _notificationId)).Status);
    }

    private static T Fake<T>(Func<MethodInfo, object?[], object?> handler) where T : class
    {
        var proxy = DispatchProxy.Create<T, SosProfileProxy>();
        ((SosProfileProxy)(object)proxy).Handler = handler;
        return proxy;
    }
}

public class SosProfileProxy : DispatchProxy
{
    public Func<MethodInfo, object?[], object?> Handler { get; set; } = null!;
    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) => Handler(targetMethod!, args!);
}
