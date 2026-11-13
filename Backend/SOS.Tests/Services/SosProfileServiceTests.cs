using System.Reflection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SOS.BLL.Services.Implementations;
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
    private readonly List<EkycVerification> _verifications = [];

    private SosProfileService Service()
    {
        var users = DispatchProxy.Create<IUserRepository, RepositoryProxy<AppUser>>();
        ((RepositoryProxy<AppUser>)(object)users).Items.Add(_user);
        var ekyc = DispatchProxy.Create<IGenericRepository<EkycVerification>, RepositoryProxy<EkycVerification>>();
        ((RepositoryProxy<EkycVerification>)(object)ekyc).Items = _verifications;
        var requests = Fake<ISosRequestRepository>((method, args) => method.Name == "GetByRequestIdAsync"
            ? Task.FromResult((Guid)args[0]! == _sosId ? new SosRequest { SosRequestId = _sosId, RequesterUserId = _user.AppUserId } : null) : throw new NotSupportedException());
        return new(requests, users, ekyc);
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
    [DataRow("USER", "Customer")]
    [DataRow("USER", "Supporter")]
    [DataRow("STAFF", "Administrator")]
    [DataRow("STAFF", "Dispatcher")]
    [DataRow("STAFF", "MapModerator")]
    public async Task SignedInAccountsCanViewWithoutNotificationOrMapVisibility(string loginType, string role)
    {
        Assert.AreEqual(_user.AppUserId,
            (await Service().GetAsync(_sosId, _viewer, loginType, role)).UserId);
        Assert.AreEqual(_user.AppUserId,
            (await Service().GetAsync(_sosId, _viewer, loginType, role, Guid.NewGuid())).UserId);
    }

    [TestMethod]
    public async Task InvalidSessionOrMissingSosStillCannotReturnProfile()
    {
        await Assert.ThrowsExactlyAsync<KeyNotFoundException>(() => Service().GetAsync(_sosId, Guid.Empty, "USER", "Customer"));
        await Assert.ThrowsExactlyAsync<KeyNotFoundException>(() => Service().GetAsync(_sosId, _viewer, "", "Customer"));
        await Assert.ThrowsExactlyAsync<KeyNotFoundException>(() => Service().GetAsync(Guid.NewGuid(), _viewer, "USER", "Customer"));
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
