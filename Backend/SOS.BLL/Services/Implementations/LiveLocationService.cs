using SOS.BLL.Services.Interfaces;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Interfaces;
using SOS.DAL.Repositories.Models;
using SOS.BLL.DTOs.SafetyCircles;
using SOS.BLL.Policies.Credibility;

namespace SOS.BLL.Services.Implementations;

public sealed class LiveLocationService : ILiveLocationService
{
    private static readonly TimeSpan Freshness = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan MaximumSampleAge = TimeSpan.FromMinutes(2);
    private readonly ISafetyCircleRepository _circles;
    private readonly ILiveLocationStore _store;
    private readonly ILiveLocationRealtimePublisher _publisher;
    private readonly TimeProvider _clock;
    private readonly ICredibilityAccessService? _credibilityAccess;

    public LiveLocationService(ISafetyCircleRepository circles, ILiveLocationStore store,
        ILiveLocationRealtimePublisher publisher, TimeProvider clock,
        ICredibilityAccessService? credibilityAccess = null)
    {
        _circles = circles;
        _store = store;
        _publisher = publisher;
        _clock = clock;
        _credibilityAccess = credibilityAccess;
    }

    public async Task<LiveLocationResponse> StartAsync(Guid userId, StartLiveLocationRequest request,
        CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty) throw new ArgumentException(null, nameof(userId));
        var ownCircle = await _circles.GetOrCreateOverviewByOwnerAsync(userId, cancellationToken)
            ?? throw new KeyNotFoundException();
        var duration = request.Duration switch
        {
            "15m" => TimeSpan.FromMinutes(15),
            "1h" => TimeSpan.FromHours(1),
            "8h" => TimeSpan.FromHours(8),
            "untilStopped" => (TimeSpan?)null,
            _ => throw new ArgumentException("Choose a valid sharing duration.", nameof(request))
        };
        var now = _clock.GetUtcNow();
        var sample = ValidateSample(request.Latitude, request.Longitude, request.Accuracy,
            request.CapturedAt, now, request.Speed, request.Device);
        var state = new LiveLocationStateData(userId, ownCircle.OwnerUser.FullName, sample,
            now, duration is { } value ? now.Add(value) : null);
        _store.Set(state);
        await PublishToEligibleCirclesAsync("LocationSharingStarted", state, now, cancellationToken);
        return ToResponse(ownCircle, state, now);
    }

    public async Task<LiveLocationResponse> UpdateAsync(Guid userId, UpdateLiveLocationRequest request,
        CancellationToken cancellationToken = default)
    {
        var now = _clock.GetUtcNow();
        if (_store.Get(userId, now) is null)
            throw new InvalidOperationException("Live location sharing is no longer active.");
        var sample = ValidateSample(request.Latitude, request.Longitude, request.Accuracy,
            request.CapturedAt, now, request.Speed, request.Device);
        if (!_store.TryUpdate(userId, sample, now, out var state) || state is null)
            throw new InvalidOperationException("Live location sharing expired or the sample is older than the latest update.");
        var circles = await EligibleCirclesAsync(userId, cancellationToken);
        foreach (var circle in circles)
            await _publisher.PublishLocationAsync("LocationUpdated", Recipients(circle),
                ToResponse(circle, state, now), cancellationToken);
        var ownCircle = circles.FirstOrDefault(circle => circle.OwnerUserId == userId)
            ?? throw new KeyNotFoundException();
        return ToResponse(ownCircle, state, now);
    }

    public Task<MyLiveLocationStatusResponse> GetStatusAsync(Guid userId)
    {
        if (userId == Guid.Empty) throw new ArgumentException(null, nameof(userId));
        var state = _store.Get(userId, _clock.GetUtcNow());
        return Task.FromResult(state is null
            ? new MyLiveLocationStatusResponse(false, null, null, null)
            : new MyLiveLocationStatusResponse(true, state.StartedAt, state.ExpiresAt,
                state.Sample.CapturedAt));
    }

    public async Task StopAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty) throw new ArgumentException(null, nameof(userId));
        if (!_store.Remove(userId)) return;
        foreach (var circle in await EligibleCirclesAsync(userId, cancellationToken))
            await _publisher.PublishStoppedAsync(Recipients(circle),
                new LiveLocationStoppedResponse(circle.CircleId, userId, false), cancellationToken);
    }

    public async Task<IReadOnlyList<LiveLocationResponse>> GetCurrentAsync(Guid userId, Guid? circleId,
        CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty) throw new ArgumentException(null, nameof(userId));
        var now = _clock.GetUtcNow();
        var visible = await CirclesForUserAsync(userId, cancellationToken);
        var states = _store.GetAll(now);
        return visible.Where(circle => circleId is null || circle.CircleId == circleId)
            .SelectMany(circle => states.Where(state => CanShare(circle, state.UserId))
                .Select(state => ToResponse(circle, state, now)))
            .ToList();
    }

    public async Task<LocationConsentResponse> UpdateConsentAsync(Guid userId, Guid circleId,
        bool consent, CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty || circleId == Guid.Empty) throw new ArgumentException("Invalid circle or user.");
        if (consent && _credibilityAccess is not null)
            await _credibilityAccess.EnsureAllowedAsync(
                userId,
                CredibilityFeatureCodes.SafetyCircleManage,
                cancellationToken);
        var member = await _circles.GetMemberByCircleAndUserAsync(circleId, userId, cancellationToken);
        if (member is null || member.Status != "accepted") throw new KeyNotFoundException();
        if (member.LocationSharingConsent == consent) return new LocationConsentResponse(circleId, consent);
        member.LocationSharingConsent = consent;
        member.UpdatedAt = _clock.GetUtcNow().UtcDateTime;
        await _circles.SaveChangesAsync(cancellationToken);
        var state = _store.Get(userId, _clock.GetUtcNow());
        if (!consent) await RevokeMemberAsync(circleId, userId, cancellationToken: cancellationToken);
        else if (state is not null)
        {
            var circle = await _circles.GetCircleWithParticipantsAsync(circleId, cancellationToken);
            if (circle is not null)
                await _publisher.PublishLocationAsync("LocationSharingStarted", Recipients(circle),
                    ToResponse(circle, state, _clock.GetUtcNow()), cancellationToken);
        }
        return new LocationConsentResponse(circleId, consent);
    }

    public async Task RevokeMemberAsync(Guid circleId, Guid userId, bool revokeAccess = false,
        CancellationToken cancellationToken = default)
    {
        if (_store.Get(userId, _clock.GetUtcNow()) is not null)
        {
            var circle = await _circles.GetCircleWithParticipantsAsync(circleId, cancellationToken);
            var recipients = circle is null ? new[] { userId } : Recipients(circle).Append(userId).Distinct().ToArray();
            await _publisher.PublishStoppedAsync(recipients,
                new LiveLocationStoppedResponse(circleId, userId, false), cancellationToken);
        }
        if (revokeAccess)
            await _publisher.PublishAccessRevokedAsync(userId, circleId, cancellationToken);
    }

    private async Task<IReadOnlyList<SafetyCircle>> EligibleCirclesAsync(Guid userId,
        CancellationToken cancellationToken) =>
        (await CirclesForUserAsync(userId, cancellationToken))
            .Where(circle => CanShare(circle, userId)).ToList();

    private async Task<IReadOnlyList<SafetyCircle>> CirclesForUserAsync(Guid userId,
        CancellationToken cancellationToken)
    {
        var own = await _circles.GetOverviewByOwnerAsync(userId, cancellationToken);
        var memberships = await _circles.GetMembershipsByUserAsync(userId, cancellationToken);
        var ids = memberships.Where(member => member.Status == "accepted")
            .Select(member => member.CircleId)
            .Concat(own is null ? Enumerable.Empty<Guid>() : new[] { own.CircleId }).Distinct();
        var result = new List<SafetyCircle>();
        foreach (var id in ids)
        {
            var circle = await _circles.GetCircleWithParticipantsAsync(id, cancellationToken);
            if (circle is not null) result.Add(circle);
        }
        return result;
    }

    private async Task PublishToEligibleCirclesAsync(string eventName, LiveLocationStateData state,
        DateTimeOffset now, CancellationToken cancellationToken)
    {
        foreach (var circle in await EligibleCirclesAsync(state.UserId, cancellationToken))
            await _publisher.PublishLocationAsync(eventName, Recipients(circle),
                ToResponse(circle, state, now), cancellationToken);
    }

    private static bool CanShare(SafetyCircle circle, Guid userId) =>
        circle.OwnerUserId == userId || circle.SafetyCircleMembers.Any(member =>
            member.MemberUserId == userId && member.Status == "accepted" && member.LocationSharingConsent);

    private static Guid[] Recipients(SafetyCircle circle) =>
        circle.SafetyCircleMembers.Where(member => member.Status == "accepted")
            .Select(member => member.MemberUserId)
            .Append(circle.OwnerUserId).Distinct().ToArray();

    private static LiveLocationSampleData ValidateSample(double latitude, double longitude,
        double? accuracy, DateTimeOffset capturedAt, DateTimeOffset now,
        double? speed, LiveDeviceStatus? device)
    {
        if (!double.IsFinite(latitude) || latitude is < -90 or > 90 ||
            !double.IsFinite(longitude) || longitude is < -180 or > 180 ||
            accuracy is { } value && (!double.IsFinite(value) || value < 0) ||
            capturedAt == default || capturedAt > now.AddSeconds(5) ||
            capturedAt < now.Subtract(MaximumSampleAge))
            throw new ArgumentException("Enter a valid, recent location sample.");
        var validSpeed = speed is { } s && double.IsFinite(s) && s >= 0 ? speed : null;
        LiveDeviceStatusData? status = null;
        if (device is not null && device.CapturedAt != default &&
            device.CapturedAt <= now.AddSeconds(5) && device.CapturedAt >= now.Subtract(Freshness))
        {
            var network = device.NetworkType is "wifi" or "mobile" or "ethernet" or "none" or "other"
                ? device.NetworkType : null;
            var ssid = device.WifiSsidConsent && network == "wifi" &&
                device.WifiSsidStatus == "available" && !string.IsNullOrWhiteSpace(device.WifiSsid) &&
                device.WifiSsid.Length <= 32 && !device.WifiSsid.Any(char.IsControl)
                    ? device.WifiSsid : null;
            var ssidStatus = !device.WifiSsidConsent ? "notShared"
                : network != "wifi" ? "notConnected"
                : ssid is not null ? "available"
                : device.WifiSsidStatus is "permissionDenied" or "unsupported"
                    ? device.WifiSsidStatus : "unavailable";
            status = new LiveDeviceStatusData(device.CapturedAt,
                device.BatteryPercentage is >= 0 and <= 100 ? device.BatteryPercentage : null,
                device.IsCharging, network, device.WifiSsidConsent, ssid, ssidStatus);
        }
        return new LiveLocationSampleData(latitude, longitude, accuracy, capturedAt, validSpeed, status);
    }

    private static LiveLocationResponse ToResponse(SafetyCircle circle, LiveLocationStateData state,
        DateTimeOffset now)
    {
        var participant = circle.OwnerUserId == state.UserId
            ? circle.OwnerUser
            : circle.SafetyCircleMembers
                .First(member => member.MemberUserId == state.UserId)
                .MemberUser;
        var evocativeName = circle.SafetyCircleMembers
            .FirstOrDefault(member => member.MemberUserId == state.UserId)
            ?.EvocativeName;
        var displayName = string.IsNullOrWhiteSpace(evocativeName)
            ? participant.FullName
            : evocativeName.Trim();
        var device = state.Sample.Device;
        var liveDevice = device is not null && now - device.CapturedAt <= Freshness
            ? new LiveDeviceStatus(device.CapturedAt, device.BatteryPercentage, device.IsCharging,
                device.NetworkType, device.WifiSsidConsent,
                device.WifiSsidConsent ? device.WifiSsid : null, device.WifiSsidStatus)
            : null;
        return new LiveLocationResponse(circle.CircleId, state.UserId, displayName, participant.AvatarUrl,
            state.Sample.Latitude, state.Sample.Longitude, state.Sample.Accuracy,
            state.Sample.CapturedAt, state.ExpiresAt, state.Sample.CapturedAt.Add(Freshness),
            now - state.Sample.CapturedAt <= Freshness, state.Sample.Speed, liveDevice);
    }
}
