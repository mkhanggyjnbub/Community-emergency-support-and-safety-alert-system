using System.Linq.Expressions;
using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SOS.BLL.DTOs.SafetyCircles;
using SOS.BLL.Services.Implementations;
using SOS.BLL.Services.Interfaces;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Implementations;
using SOS.DAL.Repositories.Interfaces;
using SOS.DAL.Repositories.Models;

namespace SOS.Tests.Services;

[TestClass]
public sealed class LiveLocationServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    [TestMethod]
    public async Task DeviceStatus_FiltersInvalidBatteryNetworkAndSpeedValues()
    {
        var context = Context();
        var result = await context.Service.StartAsync(context.UserId,
            new StartLiveLocationRequest("15m", 10.77, 106.70, 5, Now, double.NaN,
                new LiveDeviceStatus(Now, 150, "invalid")));

        Assert.IsNull(result.Speed);
        Assert.IsNull(result.Device!.BatteryPercentage);
        Assert.IsNull(result.Device.NetworkType);
        Assert.IsNull(context.Store.Get(context.UserId, Now)!.Sample.Device!.NetworkType);
    }

    [TestMethod]
    public async Task DeviceStatus_PreservesBatteryAndNetworkAndClearsMissingUpdates()
    {
        var context = Context();
        var result = await context.Service.StartAsync(context.UserId,
            new StartLiveLocationRequest("15m", 10.77, 106.70, 5, Now, 3,
                new LiveDeviceStatus(Now, 65, "wifi")));
        var device = result.Device!;
        Assert.AreEqual(65, device.BatteryPercentage);
        Assert.AreEqual("wifi", device.NetworkType);
        Assert.AreEqual(3d, result.Speed);
        var publishedDevice = context.Publisher.LastLocation?.Device;
        Assert.AreEqual(device, publishedDevice);
        CollectionAssert.AreEquivalent(
            new[] { "capturedAt", "batteryPercentage", "networkType" },
            JsonSerializer.SerializeToElement(
                    publishedDevice!,
                    new JsonSerializerOptions(JsonSerializerDefaults.Web))
                .EnumerateObject()
                .Select(property => property.Name)
                .ToArray());

        var updated = await context.Service.UpdateAsync(context.UserId,
            new UpdateLiveLocationRequest(10.77, 106.70, 5, Now));
        Assert.IsNull(updated.Device);
        Assert.IsNull(context.Store.Get(context.UserId, Now)!.Sample.Device);
    }

    [TestMethod]
    public async Task DeviceStatus_DoesNotExposeStaleDeviceSnapshot()
    {
        var clock = new TestTimeProvider(Now);
        var context = Context(clock);
        var started = await context.Service.StartAsync(context.UserId,
            new StartLiveLocationRequest("15m", 10.77, 106.70, 5, Now, null,
                new LiveDeviceStatus(Now, 65, "mobile")));
        Assert.AreEqual("mobile", started.Device!.NetworkType);

        clock.UtcNow = Now.AddSeconds(31);
        var visible = await context.Service.GetCurrentAsync(context.Circle.OwnerUserId, context.Circle.CircleId);
        Assert.IsFalse(visible.Single().IsLive);
        Assert.IsNull(visible.Single().Device);
    }

    [TestMethod]
    public async Task DeviceStatus_IsInaccessibleToOutsidersAndAfterConsentRevocationOrStop()
    {
        var context = Context();
        await context.Service.StartAsync(context.UserId,
            new StartLiveLocationRequest("15m", 10.77, 106.70, 5, Now, null,
                new LiveDeviceStatus(Now, 65, "wifi")));
        Assert.AreEqual(0, (await context.Service.GetCurrentAsync(Guid.NewGuid(), context.Circle.CircleId)).Count);
        Assert.AreEqual(1, (await context.Service.GetCurrentAsync(context.Circle.OwnerUserId, context.Circle.CircleId)).Count);

        await context.Service.UpdateConsentAsync(context.UserId, context.Circle.CircleId, false);
        Assert.AreEqual(0, (await context.Service.GetCurrentAsync(context.Circle.OwnerUserId, context.Circle.CircleId)).Count);
        await context.Service.StopAsync(context.UserId);
        Assert.AreEqual(0, (await context.Service.GetCurrentAsync(context.UserId, null)).Count);
    }

    [TestMethod]
    public void DeviceStatus_ContractContainsOnlySupportedProperties()
    {
        var properties = typeof(LiveDeviceStatus).GetProperties()
            .Select(property => property.Name)
            .ToArray();

        CollectionAssert.AreEquivalent(
            new[] { "CapturedAt", "BatteryPercentage", "NetworkType" },
            properties);

        var json = JsonSerializer.SerializeToElement(
            new LiveDeviceStatus(Now, 80, "wifi"),
            new JsonSerializerOptions(JsonSerializerDefaults.Web));
        CollectionAssert.AreEquivalent(
            new[] { "capturedAt", "batteryPercentage", "networkType" },
            json.EnumerateObject().Select(property => property.Name).ToArray());
    }

    [TestMethod]
    public async Task RealtimeLocation_ExcludesPendingRecipients()
    {
        var context = Context();
        var pendingUser = Guid.NewGuid();
        context.Circle.SafetyCircleMembers.Add(new SafetyCircleMember
        {
            MemberUserId = pendingUser, Status = "invited"
        });
        await context.Service.StartAsync(context.UserId,
            new StartLiveLocationRequest("15m", 10.77, 106.70, 5, Now));
        Assert.IsFalse(context.Publisher.LocationRecipients.Contains(pendingUser));
        Assert.IsTrue(context.Publisher.LocationRecipients.Contains(context.Circle.OwnerUserId));
    }

    [TestMethod]
    [TestCategory("UT083-01")]
    public async Task StartAsync_WithValidDuration_StoresAndPublishesLocation()
    {
        var context = Context();

        var result = await context.Service.StartAsync(context.UserId,
            new StartLiveLocationRequest("15m", 10.77, 106.70, 5, Now));

        Assert.AreEqual(Now.AddMinutes(15), result.ExpiresAt);
        Assert.IsTrue(result.IsLive);
        Assert.IsNotNull(context.Store.Get(context.UserId, Now));
        Assert.AreEqual("LocationSharingStarted", context.Publisher.LastEventName);
    }

    [TestMethod]
    public async Task GetCurrentAsync_UsesCircleSpecificNameAndAvatar()
    {
        var context = Context();
        context.Repository.Member!.EvocativeName = "My trusted friend";
        context.Repository.Member.MemberUser.AvatarUrl = "https://cdn.example/member.png";
        await context.Service.StartAsync(context.UserId,
            new StartLiveLocationRequest("15m", 10.77, 106.70, 5, Now));

        var result = await context.Service.GetCurrentAsync(
            context.Circle.OwnerUserId, context.Circle.CircleId);

        Assert.HasCount(1, result);
        Assert.AreEqual("My trusted friend", result[0].DisplayName);
        Assert.AreEqual("https://cdn.example/member.png", result[0].AvatarUrl);
    }

    [TestMethod]
    [TestCategory("UT083-02")]
    public async Task StartAsync_WithInvalidDuration_RejectsWithoutStoringLocation()
    {
        var context = Context();

        var exception = await Assert.ThrowsExactlyAsync<ArgumentException>(() =>
            context.Service.StartAsync(context.UserId,
                new StartLiveLocationRequest("30m", 10.77, 106.70, 5, Now)));

        Assert.AreEqual("Choose a valid sharing duration. (Parameter 'request')", exception.Message);
        Assert.IsNull(context.Store.Get(context.UserId, Now));
        Assert.AreEqual(0, context.Publisher.LocationPublishCount);
    }

    [TestMethod]
    [TestCategory("UT083-03")]
    public async Task StartAsync_WithSampleExactlyTwoMinutesOld_AcceptsBoundarySample()
    {
        var context = Context();

        var result = await context.Service.StartAsync(context.UserId,
            new StartLiveLocationRequest("untilStopped", 10.77, 106.70, 5, Now.AddMinutes(-2)));

        Assert.IsNull(result.ExpiresAt);
        Assert.AreEqual(Now.AddMinutes(-2), result.CapturedAt);
        Assert.IsFalse(result.IsLive);
    }

    [TestMethod]
    [TestCategory("UT083-04")]
    public async Task StartAsync_WithSampleAtMaximumFutureSkew_AcceptsBoundarySample()
    {
        var context = Context();

        var result = await context.Service.StartAsync(context.UserId,
            new StartLiveLocationRequest("15m", 10.77, 106.70, 5, Now.AddSeconds(5)));

        Assert.AreEqual(Now.AddSeconds(5), result.CapturedAt);
        Assert.IsNotNull(context.Store.Get(context.UserId, Now));
        Assert.AreEqual("LocationSharingStarted", context.Publisher.LastEventName);
    }

    [TestMethod]
    [TestCategory("UT083-05")]
    public async Task StartAsync_WithSampleOlderThanTwoMinutes_RejectsBeforeStoreOrPublish()
    {
        var context = Context();

        var exception = await Assert.ThrowsExactlyAsync<ArgumentException>(() =>
            context.Service.StartAsync(context.UserId,
                new StartLiveLocationRequest(
                    "15m", 10.77, 106.70, 5, Now.AddMinutes(-2).AddTicks(-1))));

        Assert.AreEqual("Enter a valid, recent location sample.", exception.Message);
        Assert.IsNull(context.Store.Get(context.UserId, Now));
        Assert.AreEqual(0, context.Publisher.LocationPublishCount);
    }

    [TestMethod]
    [TestCategory("UT084-01")]
    public async Task UpdateAsync_WithActiveSharing_UpdatesAndPublishesSample()
    {
        var context = Context();
        await context.Service.StartAsync(context.UserId,
            new StartLiveLocationRequest("1h", 10.77, 106.70, 5, Now.AddSeconds(-1)));

        var result = await context.Service.UpdateAsync(context.UserId,
            new UpdateLiveLocationRequest(10.78, 106.71, 3, Now));

        Assert.AreEqual(10.78, result.Latitude, 0.000001);
        Assert.AreEqual("LocationUpdated", context.Publisher.LastEventName);
        Assert.AreEqual(Now, context.Store.Get(context.UserId, Now)!.Sample.CapturedAt);
    }

    [TestMethod]
    [TestCategory("UT084-02")]
    public async Task UpdateAsync_WhenSharingIsInactive_ThrowsWithoutPublishing()
    {
        var context = Context();

        var exception = await Assert.ThrowsExactlyAsync<InvalidOperationException>(() =>
            context.Service.UpdateAsync(context.UserId,
                new UpdateLiveLocationRequest(10.77, 106.70, 5, Now)));

        Assert.AreEqual("Live location sharing is no longer active.", exception.Message);
        Assert.AreEqual(0, context.Publisher.LocationPublishCount);
    }

    [TestMethod]
    [TestCategory("UT084-03")]
    public async Task UpdateAsync_WithSampleExactlyTwoMinutesOld_AcceptsBoundarySample()
    {
        var context = Context();
        await context.Service.StartAsync(context.UserId,
            new StartLiveLocationRequest("1h", 10.77, 106.70, 5, Now.AddMinutes(-2)));

        var result = await context.Service.UpdateAsync(context.UserId,
            new UpdateLiveLocationRequest(10.78, 106.71, 3, Now.AddMinutes(-2)));

        Assert.AreEqual(Now.AddMinutes(-2), result.CapturedAt);
        Assert.IsFalse(result.IsLive);
    }

    [TestMethod]
    [TestCategory("UT084-04")]
    public async Task UpdateAsync_WithOlderSample_RetainsLatestStateWithoutPublishingUpdate()
    {
        var context = Context();
        await context.Service.StartAsync(context.UserId,
            new StartLiveLocationRequest("1h", 10.77, 106.70, 5, Now));
        var publishesBeforeUpdate = context.Publisher.LocationPublishCount;

        var exception = await Assert.ThrowsExactlyAsync<InvalidOperationException>(() =>
            context.Service.UpdateAsync(context.UserId,
                new UpdateLiveLocationRequest(10.78, 106.71, 3, Now.AddSeconds(-1))));

        Assert.AreEqual(
            "Live location sharing expired or the sample is older than the latest update.",
            exception.Message);
        Assert.AreEqual(Now, context.Store.Get(context.UserId, Now)!.Sample.CapturedAt);
        Assert.AreEqual(publishesBeforeUpdate, context.Publisher.LocationPublishCount);
    }

    [TestMethod]
    [TestCategory("UT084-05")]
    public async Task UpdateAsync_WhenEligibleCirclesDoNotContainOwnCircle_UpdatesThenThrows()
    {
        var context = Context(includeOwnCircleInEligible: false);
        await context.Service.StartAsync(context.UserId,
            new StartLiveLocationRequest("1h", 10.77, 106.70, 5, Now.AddSeconds(-1)));

        await Assert.ThrowsExactlyAsync<KeyNotFoundException>(() =>
            context.Service.UpdateAsync(context.UserId,
                new UpdateLiveLocationRequest(10.78, 106.71, 3, Now)));

        Assert.AreEqual(Now, context.Store.Get(context.UserId, Now)!.Sample.CapturedAt);
        Assert.AreEqual("LocationUpdated", context.Publisher.LastEventName);
    }

    [TestMethod]
    [TestCategory("UT085-01")]
    public async Task GetStatusAsync_WithActiveSharing_ReturnsStoredTimestamps()
    {
        var context = Context();
        await context.Service.StartAsync(context.UserId,
            new StartLiveLocationRequest("15m", 10.77, 106.70, 5, Now));

        var result = await context.Service.GetStatusAsync(context.UserId);

        Assert.IsTrue(result.Active);
        Assert.AreEqual(Now, result.StartedAt);
        Assert.AreEqual(Now.AddMinutes(15), result.ExpiresAt);
        Assert.AreEqual(Now, result.LastCapturedAt);
    }

    [TestMethod]
    [TestCategory("UT085-02")]
    public async Task GetStatusAsync_WithoutSharing_ReturnsInactiveStatus()
    {
        var context = Context();

        var result = await context.Service.GetStatusAsync(context.UserId);

        Assert.IsFalse(result.Active);
        Assert.IsNull(result.StartedAt);
        Assert.IsNull(result.ExpiresAt);
        Assert.IsNull(result.LastCapturedAt);
    }

    [TestMethod]
    [TestCategory("UT085-03")]
    public async Task GetStatusAsync_AtExactExpiryBoundary_ReturnsInactiveStatus()
    {
        var clock = new TestTimeProvider(Now);
        var context = Context(clock);
        await context.Service.StartAsync(context.UserId,
            new StartLiveLocationRequest("15m", 10.77, 106.70, 5, Now));
        clock.UtcNow = Now.AddMinutes(15);

        var result = await context.Service.GetStatusAsync(context.UserId);

        Assert.IsFalse(result.Active);
        Assert.IsNull(context.Store.Get(context.UserId, clock.UtcNow));
    }

    [TestMethod]
    [TestCategory("UT085-04")]
    public async Task GetStatusAsync_WithEmptyUserId_RejectsBeforeStoreLookup()
    {
        var context = Context();
        var lookupsBeforeCall = context.Store.GetCount;

        await Assert.ThrowsExactlyAsync<ArgumentException>(() =>
            context.Service.GetStatusAsync(Guid.Empty));

        Assert.AreEqual(lookupsBeforeCall, context.Store.GetCount);
    }

    [TestMethod]
    [TestCategory("UT086-01")]
    public async Task UpdateConsentAsync_ForAcceptedMember_SavesAndPublishesActiveLocation()
    {
        var context = Context(memberConsent: false);
        await context.Service.StartAsync(context.UserId,
            new StartLiveLocationRequest("1h", 10.77, 106.70, 5, Now));

        var result = await context.Service.UpdateConsentAsync(
            context.UserId, context.Circle.CircleId, true);

        Assert.IsTrue(result.LocationSharingConsent);
        Assert.IsTrue(context.Repository.Member!.LocationSharingConsent);
        Assert.AreEqual(Now.UtcDateTime, context.Repository.Member.UpdatedAt);
        Assert.AreEqual(1, context.Repository.SaveCount);
        Assert.AreEqual("LocationSharingStarted", context.Publisher.LastEventName);
    }

    [TestMethod]
    [TestCategory("UT086-02")]
    public async Task UpdateConsentAsync_WhenMembershipIsNotAccepted_ThrowsWithoutSaving()
    {
        var context = Context(memberStatus: "invited");

        await Assert.ThrowsExactlyAsync<KeyNotFoundException>(() =>
            context.Service.UpdateConsentAsync(context.UserId, context.Circle.CircleId, true));

        Assert.AreEqual(0, context.Repository.SaveCount);
        Assert.AreEqual(0, context.Publisher.LocationPublishCount);
    }

    [TestMethod]
    [TestCategory("UT086-03")]
    public async Task UpdateConsentAsync_WhenConsentIsUnchanged_ReturnsWithoutSaving()
    {
        var context = Context(memberConsent: true);

        var result = await context.Service.UpdateConsentAsync(
            context.UserId, context.Circle.CircleId, true);

        Assert.IsTrue(result.LocationSharingConsent);
        Assert.AreEqual(0, context.Repository.SaveCount);
        Assert.AreEqual(0, context.Publisher.LocationPublishCount);
    }

    [TestMethod]
    [TestCategory("UT086-04")]
    public async Task UpdateConsentAsync_DisablingActiveSharing_SavesAndPublishesStoppedWithoutRemovingState()
    {
        var context = Context(memberConsent: true);
        await context.Service.StartAsync(context.UserId,
            new StartLiveLocationRequest("1h", 10.77, 106.70, 5, Now));

        var result = await context.Service.UpdateConsentAsync(
            context.UserId, context.Circle.CircleId, false);

        Assert.IsFalse(result.LocationSharingConsent);
        Assert.IsFalse(context.Repository.Member!.LocationSharingConsent);
        Assert.AreEqual(Now.UtcDateTime, context.Repository.Member.UpdatedAt);
        Assert.AreEqual(1, context.Repository.SaveCount);
        Assert.AreEqual(1, context.Publisher.StoppedPublishCount);
        CollectionAssert.AreEquivalent(
            new[] { context.UserId, context.Circle.OwnerUserId },
            context.Publisher.LastStoppedRecipients.ToArray());
        Assert.IsNotNull(context.Store.Get(context.UserId, Now));
    }

    [TestMethod]
    [TestCategory("UT086-05")]
    public async Task UpdateConsentAsync_AtExactSharingExpiry_SavesWithoutPublishingStartedLocation()
    {
        var start = Now.AddMinutes(-15);
        var clock = new TestTimeProvider(start);
        var context = Context(clock, memberConsent: false);
        await context.Service.StartAsync(context.UserId,
            new StartLiveLocationRequest("15m", 10.77, 106.70, 5, start));
        var publishesBeforeConsent = context.Publisher.LocationPublishCount;
        clock.UtcNow = Now;

        var result = await context.Service.UpdateConsentAsync(
            context.UserId, context.Circle.CircleId, true);

        Assert.IsTrue(result.LocationSharingConsent);
        Assert.AreEqual(1, context.Repository.SaveCount);
        Assert.AreEqual(publishesBeforeConsent, context.Publisher.LocationPublishCount);
        Assert.IsNull(context.Store.Get(context.UserId, Now));
    }

    private static TestContextData Context(TestTimeProvider? clock = null,
        string memberStatus = "accepted", bool memberConsent = true,
        bool includeOwnCircleInEligible = true)
    {
        var userId = Guid.NewGuid();
        var ownerId = Guid.NewGuid();
        var circle = new SafetyCircle
        {
            CircleId = Guid.NewGuid(), OwnerUserId = ownerId, CircleName = "Family",
            OwnerUser = new AppUser { AppUserId = ownerId, FullName = "Owner" }
        };
        var member = new SafetyCircleMember
        {
            CircleMemberId = Guid.NewGuid(), CircleId = circle.CircleId,
            MemberUserId = userId, Status = memberStatus,
            LocationSharingConsent = memberConsent, Circle = circle,
            MemberUser = new AppUser { AppUserId = userId, FullName = "Member" }
        };
        circle.SafetyCircleMembers.Add(member);
        var ownCircle = new SafetyCircle
        {
            CircleId = Guid.NewGuid(),
            OwnerUserId = userId,
            CircleName = "Own circle",
            OwnerUser = member.MemberUser
        };
        var repository = new CircleRepositoryStub(
            circle, ownCircle, member, includeOwnCircleInEligible);
        var store = new TrackingLiveLocationStore();
        var publisher = new PublisherStub();
        var time = clock ?? new TestTimeProvider(Now);
        return new TestContextData(userId, circle, repository, store, publisher,
            new LiveLocationService(repository, store, publisher, time));
    }

    private sealed record TestContextData(Guid UserId, SafetyCircle Circle,
        CircleRepositoryStub Repository, TrackingLiveLocationStore Store,
        PublisherStub Publisher, LiveLocationService Service);

    private sealed class TestTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public DateTimeOffset UtcNow { get; set; } = utcNow;
        public override DateTimeOffset GetUtcNow() => UtcNow;
    }

    private sealed class PublisherStub : ILiveLocationRealtimePublisher
    {
        public HashSet<Guid> LocationRecipients { get; } = [];
        public string? LastEventName { get; private set; }
        public LiveLocationResponse? LastLocation { get; private set; }
        public int LocationPublishCount { get; private set; }
        public int StoppedPublishCount { get; private set; }
        public IReadOnlyCollection<Guid> LastStoppedRecipients { get; private set; } = [];

        public Task PublishLocationAsync(string eventName, IReadOnlyCollection<Guid> recipients,
            LiveLocationResponse location, CancellationToken cancellationToken)
        {
            LastEventName = eventName;
            LastLocation = location;
            LocationRecipients.UnionWith(recipients);
            LocationPublishCount++;
            return Task.CompletedTask;
        }

        public Task PublishStoppedAsync(IReadOnlyCollection<Guid> recipients,
            LiveLocationStoppedResponse stopped, CancellationToken cancellationToken)
        {
            StoppedPublishCount++;
            LastStoppedRecipients = recipients;
            return Task.CompletedTask;
        }

        public Task PublishAccessRevokedAsync(Guid userId, Guid circleId,
            CancellationToken cancellationToken) => Task.CompletedTask;
    }

    private sealed class TrackingLiveLocationStore : ILiveLocationStore
    {
        private readonly InMemoryLiveLocationStore _inner = new();
        public int GetCount { get; private set; }

        public LiveLocationStateData? Get(Guid userId, DateTimeOffset now)
        {
            GetCount++;
            return _inner.Get(userId, now);
        }

        public IReadOnlyList<LiveLocationStateData> GetAll(DateTimeOffset now) =>
            _inner.GetAll(now);

        public void Set(LiveLocationStateData state) => _inner.Set(state);

        public bool TryUpdate(Guid userId, LiveLocationSampleData sample,
            DateTimeOffset now, out LiveLocationStateData? updated) =>
            _inner.TryUpdate(userId, sample, now, out updated);

        public bool Remove(Guid userId) => _inner.Remove(userId);
    }

    private sealed class CircleRepositoryStub(
        SafetyCircle circle,
        SafetyCircle ownCircle,
        SafetyCircleMember member,
        bool includeOwnCircleInEligible)
        : ISafetyCircleRepository
    {
        public SafetyCircleMember? Member => member;
        public int SaveCount { get; private set; }

        public Task<SafetyCircle?> GetOverviewByOwnerAsync(Guid ownerUserId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<SafetyCircle?>(
                circle.OwnerUserId == ownerUserId
                    ? circle
                    : includeOwnCircleInEligible && ownCircle.OwnerUserId == ownerUserId
                        ? ownCircle
                        : null);

        public Task<SafetyCircle?> GetOrCreateOverviewByOwnerAsync(Guid ownerUserId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<SafetyCircle?>(
                ownCircle.OwnerUserId == ownerUserId ? ownCircle : null);

        public Task<IReadOnlyList<SafetyCircleMember>> GetMembershipsByUserAsync(Guid memberUserId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<SafetyCircleMember>>(
                member.MemberUserId == memberUserId ? [member] : []);

        public Task<SafetyCircle?> GetCircleWithParticipantsAsync(Guid circleId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<SafetyCircle?>(
                circle.CircleId == circleId
                    ? circle
                    : ownCircle.CircleId == circleId ? ownCircle : null);

        public Task<SafetyCircleMember?> GetMemberByCircleAndUserAsync(Guid circleId, Guid memberUserId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<SafetyCircleMember?>(member.CircleId == circleId && member.MemberUserId == memberUserId
                ? member : null);

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            SaveCount++;
            return Task.FromResult(1);
        }

        public Task<(IReadOnlyList<SafetyCircleMember> Items, int TotalCount)> GetPageAsync(
            Expression<Func<SafetyCircleMember, bool>> predicate,
            Expression<Func<SafetyCircleMember, object>> orderBy, int page, int pageSize,
            CancellationToken cancellationToken = default,
            params Expression<Func<SafetyCircleMember, object>>[] includes) => throw new NotSupportedException();
        public Task<IReadOnlyList<SafetyCircleMember>> GetMembersByOwnerAsync(Guid ownerUserId, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<SafetyCircleMember>>([]);
        public Task<IReadOnlySet<Guid>> GetAcceptedParticipantUserIdsAsync(Guid userId, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlySet<Guid>>(new HashSet<Guid>());
        public Task<SafetyCircleMember?> GetMemberAsync(Guid ownerUserId, Guid memberId, CancellationToken cancellationToken = default) => Task.FromResult<SafetyCircleMember?>(null);
        public Task<AppUser?> GetActiveUserByConnectionCodeAsync(string connectionCode, CancellationToken cancellationToken = default) => Task.FromResult<AppUser?>(null);
        public Task<ISafetyCircleJoinTransaction?> BeginJoinRequestAsync(Guid circleId, CancellationToken cancellationToken = default) => Task.FromResult<ISafetyCircleJoinTransaction?>(null);
        public Task SaveJoinRequestAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<SafetyCircleMember?> GetPendingRequestAsync(Guid ownerUserId, Guid memberId, CancellationToken cancellationToken = default) => Task.FromResult<SafetyCircleMember?>(null);
        public Task<SafetyCircleMember?> GetByIdAsync(object[] keyValues, CancellationToken cancellationToken = default) => Task.FromResult<SafetyCircleMember?>(null);
        public Task<IReadOnlyList<SafetyCircleMember>> GetAllAsync(CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<SafetyCircleMember>>([]);
        public Task<SafetyCircleMember?> FirstOrDefaultAsync(Expression<Func<SafetyCircleMember, bool>> predicate, CancellationToken cancellationToken = default) => Task.FromResult<SafetyCircleMember?>(null);
        public Task<bool> ExistsAsync(Expression<Func<SafetyCircleMember, bool>> predicate, CancellationToken cancellationToken = default) => Task.FromResult(false);
        public Task<int> CountAsync(Expression<Func<SafetyCircleMember, bool>>? predicate = null, CancellationToken cancellationToken = default) => Task.FromResult(0);
        public Task AddAsync(SafetyCircleMember entity, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task AddRangeAsync(IEnumerable<SafetyCircleMember> entities, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public void Update(SafetyCircleMember entity) { }
        public void Delete(SafetyCircleMember entity) { }
        public void DeleteRange(IEnumerable<SafetyCircleMember> entities) { }
    }
}
