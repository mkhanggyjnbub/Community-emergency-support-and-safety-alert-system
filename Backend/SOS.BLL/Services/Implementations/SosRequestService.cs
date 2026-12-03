using NetTopologySuite.Geometries;
using SOS.BLL.Mappings;
using SOS.BLL.Services.Interfaces;
using SOS.BLL.Validators;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Interfaces;
using SOS.BLL.DTOs.SosRequests;
using System.Text.Json;
using SOS.Shared.Constants;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace SOS.BLL.Services.Implementations;

public sealed class SosRequestService : ISosRequestService
{
    private readonly ISosRequestRepository _sosRequestRepository;
    private readonly IUserRepository _userRepository;
    private readonly INotificationService _notificationService;
    private readonly ISafetyCircleRepository _safetyCircleRepository;
    private readonly ISosDispatchService? _sosDispatchService;
    private readonly ISosRealtimePublisher? _realtime;
    private readonly IRescueRepository? _rescueRepository;
    private readonly ILogger<SosRequestService> _logger;

    public SosRequestService(
        ISosRequestRepository sosRequestRepository,
        IUserRepository userRepository,
        INotificationService notificationService,
        ISafetyCircleRepository safetyCircleRepository,
        ILogger<SosRequestService>? logger = null,
        ISosDispatchService? sosDispatchService = null,
        ISosRealtimePublisher? realtime = null,
        IRescueRepository? rescueRepository = null)
    {
        _sosRequestRepository = sosRequestRepository;
        _userRepository = userRepository;
        _notificationService = notificationService;
        _safetyCircleRepository = safetyCircleRepository;
        _logger = logger ?? NullLogger<SosRequestService>.Instance;
        _sosDispatchService = sosDispatchService;
        _realtime = realtime;
        _rescueRepository = rescueRepository;
    }

    public async Task<IReadOnlyList<ActiveSosMapResponse>> GetActiveForMapAsync(
        Guid actorId,
        string loginType,
        string role,
        CancellationToken cancellationToken = default)
    {
        if (actorId == Guid.Empty) throw new ArgumentException(null, nameof(actorId));

        var audience = await BuildMapAudienceAsync(
            actorId, loginType, role, cancellationToken);
        var activeRequests = audience.IsDispatcher
            ? await _sosRequestRepository.GetActiveAsync(cancellationToken)
            : await _sosRequestRepository.GetActiveMapCandidatesAsync(
                actorId,
                audience.IsUser,
                audience.SupporterAccountIsActive,
                audience.CircleParticipants,
                cancellationToken);
        return activeRequests
            .Where(request => IsActiveMapRequest(request) && CanViewOnMap(request, audience))
            .Select(ToActiveMapResponse)
            .ToList();
    }

    public async Task<SosMapDetailResponse> GetMapDetailAsync(
        Guid sosRequestId,
        Guid actorId,
        string loginType,
        string role,
        CancellationToken cancellationToken = default)
    {
        if (sosRequestId == Guid.Empty)
            throw new ArgumentException(null, nameof(sosRequestId));
        if (actorId == Guid.Empty)
            throw new ArgumentException(null, nameof(actorId));

        var audience = await BuildMapAudienceAsync(
            actorId, loginType, role, cancellationToken);
        var request = await _sosRequestRepository.GetActiveMapRequestAsync(
            sosRequestId,
            cancellationToken);
        if (request is null || !IsActiveMapRequest(request) || !CanViewOnMap(request, audience))
            throw new KeyNotFoundException();

        return new SosMapDetailResponse
        {
            SosRequestId = request.SosRequestId,
            RequesterName = request.RequesterUser.FullName,
            RequesterPhoneNumber = request.RequesterUser.PhoneNumber,
            RequesterAvatarUrl = request.RequesterUser.AvatarUrl,
            SosImageUrl = null
        };
    }

    public async Task<IReadOnlyList<ActiveSosMapResponse>> GetForDispatcherMonitoringAsync(
        Guid actorId,
        string loginType,
        string role,
        CancellationToken cancellationToken = default)
    {
        if (actorId == Guid.Empty) throw new ArgumentException(null, nameof(actorId));
        if (!string.Equals(loginType, AuthConstants.StaffLoginType, StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(role, "Dispatcher", StringComparison.OrdinalIgnoreCase))
            throw new UnauthorizedAccessException();

        var requests = await _sosRequestRepository.GetMonitoringAsync(cancellationToken);
        return requests
            .Where(request => ReadAudienceSetting(
                request.SettingsSnapshot,
                "notifyContacts",
                request.RequesterUser.NotifyContacts))
            .Select(ToActiveMapResponse)
            .ToList();
    }

    public async Task<SosTrackingResponse> GetTrackingForDispatcherAsync(
        Guid sosRequestId,
        string loginType,
        string role,
        CancellationToken cancellationToken = default)
    {
        if (sosRequestId == Guid.Empty)
            throw new ArgumentException(null, nameof(sosRequestId));
        if (!string.Equals(loginType, AuthConstants.StaffLoginType, StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(role, "Dispatcher", StringComparison.OrdinalIgnoreCase))
            throw new UnauthorizedAccessException();

        var request = await _sosRequestRepository.GetTrackingAsync(
            sosRequestId,
            cancellationToken) ?? throw new KeyNotFoundException();
        if (request.Status is not ("pending" or "active" or "pending_confirmation" or
                "resolved" or "completed" or "closed" or "cancelled") || !ReadAudienceSetting(
                request.SettingsSnapshot,
                "notifyContacts",
                request.RequesterUser.NotifyContacts))
            throw new KeyNotFoundException();
        return ToTrackingResponse(request);
    }

    public async Task<SosTrackingResponse> GetTrackingForRequesterAsync(
        Guid sosRequestId,
        Guid requesterUserId,
        CancellationToken cancellationToken = default)
    {
        if (sosRequestId == Guid.Empty)
            throw new ArgumentException(null, nameof(sosRequestId));
        if (requesterUserId == Guid.Empty)
            throw new ArgumentException(null, nameof(requesterUserId));

        var request = await _sosRequestRepository.GetTrackingAsync(
            sosRequestId,
            cancellationToken) ?? throw new KeyNotFoundException();
        if (request.RequesterUserId != requesterUserId ||
            request.Status is not ("pending" or "active" or "pending_confirmation"))
            throw new KeyNotFoundException();

        return ToTrackingResponse(request);
    }

    private static SosTrackingResponse ToTrackingResponse(SosRequest request)
    {
        var location = request.LastLocation ?? request.Location;
        var capturedAt = request.LastLocationCapturedAt ?? request.LocationCapturedAt;
        var trackedStatuses = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "accepted", "en_route", "arrived", "reserved"
        };
        var supporters = request.RescueRequests
            .OrderBy(rescue => rescue.AssignedAt)
            .ThenBy(rescue => rescue.RescueRequestId)
            .Select(rescue =>
            {
                var mayExposeLiveLocation = trackedStatuses.Contains(rescue.Status) &&
                    rescue.SupporterUser.SupportLocation is not null;
                return new SosTrackingSupporterResponse
                {
                    RescueRequestId = rescue.RescueRequestId,
                    SupporterUserId = rescue.SupporterUserId,
                    AdditionalRescueRequestId = rescue.AdditionalRescueRequestId,
                    SupporterName = rescue.SupporterUser.FullName,
                    SupporterAvatarUrl = rescue.SupporterUser.AvatarUrl,
                    SupporterPhoneNumber = rescue.SupporterUser.PhoneNumber,
                    Status = rescue.Status,
                    AssignedAt = ToOffset(rescue.AssignedAt),
                    RespondedAt = ToOffset(rescue.RespondedAt),
                    CompletionSubmittedAt = ToOffset(rescue.CompletionSubmittedAt),
                    CompletedAt = ToOffset(rescue.CompletedAt),
                    ReviewedAt = ToOffset(rescue.ReviewedAt),
                    CancelReason = rescue.CancelReason,
                    CancelledAt = ToOffset(rescue.CancelledAt),
                    Latitude = mayExposeLiveLocation
                        ? rescue.SupporterUser.SupportLocation!.Y
                        : null,
                    Longitude = mayExposeLiveLocation
                        ? rescue.SupporterUser.SupportLocation!.X
                        : null,
                    LocationCapturedAt = mayExposeLiveLocation
                        ? ToOffset(rescue.SupporterUser.SupportLocationCapturedAt)
                        : null
                };
            })
            .ToList();

        return new SosTrackingResponse
        {
            SosRequestId = request.SosRequestId,
            RequesterUserId = request.RequesterUserId,
            RequesterName = request.RequesterUser.FullName,
            RequesterPhoneNumber = request.RequesterUser.PhoneNumber,
            RequesterAvatarUrl = request.RequesterUser.AvatarUrl,
            Message = request.MessageSnapshot,
            Latitude = location.Y,
            Longitude = location.X,
            LocationAccuracyM = request.LocationAccuracyM,
            LocationCapturedAt = ToOffset(capturedAt),
            DangerLevel = request.DangerLevel,
            Status = request.Status,
            TriggeredAt = ToOffset(request.TriggeredAt),
            ClosedAt = ToOffset(request.ClosedAt),
            AcceptedSupporterCount = supporters.Count(item =>
                item.Status is "accepted" or "en_route" or "arrived" or
                    "reserved" or "pending_review" or "completed"),
            Supporters = supporters,
            AdditionalRescueRequests = request.AdditionalRescueRequests
                .OrderBy(item => item.CreatedAt)
                .ThenBy(item => item.AdditionalRescueRequestId)
                .Select(item => new SosTrackingAdditionalRescueResponse
                {
                    AdditionalRescueRequestId = item.AdditionalRescueRequestId,
                    RequestingRescueRequestId = item.RequestingRescueRequestId,
                    RequestingSupporterUserId = item.RequestingSupporterUserId,
                    Reason = item.Reason,
                    RequestedSupporterCount = item.RequestedSupporterCount,
                    AcceptedSupporterCount = item.AcceptedSupporterCount,
                    Status = item.Status,
                    CreatedAt = ToOffset(item.CreatedAt),
                    ExpiresAt = ToOffset(item.ExpiresAt),
                    FulfilledAt = ToOffset(item.FulfilledAt)
                })
                .ToList(),
            CompletionConfirmation = request.CompletionConfirmations
                .OrderByDescending(item => item.StartedAt)
                .ThenByDescending(item => item.ConfirmationId)
                .Select(item => new SosCompletionConfirmationResponse(
                    item.ConfirmationId,
                    item.InitiatedByRescueRequestId,
                    item.AttemptNumber,
                    item.Status,
                    ToOffset(item.StartedAt),
                    ToOffset(item.ExpiresAt),
                    ToOffset(item.RespondedAt),
                    item.ContinueReason,
                    item.ContinueDescription,
                    item.ContinueEvidenceUrl))
                .FirstOrDefault()
        };
    }

    public async Task<CreateSosResponse> CreateAsync(
        Guid requesterUserId,
        CreateSosRequest request,
        CancellationToken cancellationToken = default)
    {
        SosRequestValidator.ValidateCreate(requesterUserId, request);

        var requester = await _userRepository.GetByIdAsync(
            [requesterUserId],
            cancellationToken);
        if (requester is null)
        {
            throw new KeyNotFoundException();
        }

        var result = await CreateOrGetAsync(
            requesterUserId,
            request,
            cancellationToken);
        var notifySupportersAndDispatchers = ReadAudienceSetting(
            result.Entity.SettingsSnapshot,
            "notifyContacts",
            requester.NotifyContacts);
        var notifySafetyCircle = ReadAudienceSetting(
            result.Entity.SettingsSnapshot,
            "notifySafetyCircle",
            requester.NotifySafetyCircle);
        if (notifySupportersAndDispatchers || notifySafetyCircle)
        {
            if (_sosDispatchService is not null)
            {
                result.Entity.RequesterUser = requester;
                await _sosDispatchService.DispatchAsync(result.Entity, notifySupportersAndDispatchers,
                    notifySafetyCircle, cancellationToken);
            }
            else
            {
                await _notificationService.NotifySosAsync(
                    requesterUserId, requester.FullName, requester.PhoneNumber,
                    result.Entity.MessageSnapshot, result.Entity.SosRequestId,
                    notifySupportersAndDispatchers, notifySafetyCircle, cancellationToken);
            }
        }

        if (result.Created && _realtime is not null)
        {
            try
            {
                await _realtime.PublishSosUpdatedAsync(
                    result.Entity.SosRequestId,
                    result.Entity.Status,
                    cancellationToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                _logger?.LogWarning(
                    exception,
                    "SOS {SosRequestId} was created, but its realtime update could not be published.",
                    result.Entity.SosRequestId);
            }
        }

        return result.Entity.ToCreateResponse(result.Created);
    }

    public async Task UpdateLocationAsync(
        Guid requesterUserId,
        Guid sosRequestId,
        UpdateSosLocationRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var now = DateTimeOffset.UtcNow;
        if (requesterUserId == Guid.Empty || sosRequestId == Guid.Empty ||
            request.Latitude is not double latitude || !double.IsFinite(latitude) ||
            latitude is < -90 or > 90 ||
            request.Longitude is not double longitude || !double.IsFinite(longitude) ||
            longitude is < -180 or > 180 || request.LocationAccuracyM < 0 ||
            request.LocationCapturedAt is not DateTimeOffset capturedAt ||
            capturedAt > now.AddMinutes(1) || capturedAt < now.AddMinutes(-5))
            throw new ArgumentException("A recent, valid GPS location is required.");

        var entity = await _sosRequestRepository.GetByRequestIdAsync(
            sosRequestId, cancellationToken) ?? throw new KeyNotFoundException();
        // Return the same response for missing SOS and SOS owned by another user.
        if (entity.RequesterUserId != requesterUserId) throw new KeyNotFoundException();
        if (!IsActiveMapRequest(entity))
            throw new InvalidOperationException("This SOS is no longer active.");

        var updated = await _sosRequestRepository.TryUpdateLocationAsync(
            sosRequestId, requesterUserId,
            new Point(longitude, latitude) { SRID = 4326 },
            request.LocationAccuracyM, capturedAt.UtcDateTime, cancellationToken);
        if (!updated || _realtime is null) return;
        try
        {
            // Coordinates stay behind the existing authorized map endpoints.
            await _realtime.PublishSosUpdatedAsync(sosRequestId, entity.Status, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _logger.LogWarning(exception,
                "SOS {SosRequestId} location was saved, but its realtime update could not be published.",
                sosRequestId);
        }
    }

    public async Task<CloseSosResponse> CloseAsync(
        Guid requesterUserId,
        Guid sosRequestId,
        CloseSosRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (requesterUserId == Guid.Empty || sosRequestId == Guid.Empty)
        {
            throw new ArgumentException("A requester and SOS request are required.");
        }

        var entity = await _sosRequestRepository.GetForUpdateAsync(
            sosRequestId,
            cancellationToken) ?? throw new KeyNotFoundException();
        EnsureSameRequester(entity, requesterUserId);

        var closeReason = NormalizeCloseReason(request.ReasonCode, request.ReasonDetail);
        IReadOnlyCollection<Guid> activeSupporterIds = [];

        if (entity.Status is "pending" or "active")
        {
            entity.Status = closeReason.Status;
            entity.ClosedAt = (request.ClosedAt ?? DateTimeOffset.UtcNow).UtcDateTime;
            entity.CloseReasonCode = closeReason.Code;
            entity.CloseReasonDetail = closeReason.Detail;
            var activeRescues = _rescueRepository is null
                ? []
                : await _rescueRepository.GetActiveBySosAsync(sosRequestId, cancellationToken);
            activeSupporterIds = activeRescues
                .Select(rescue => rescue.SupporterUserId)
                .Distinct()
                .ToArray();
            foreach (var rescue in activeRescues)
            {
                rescue.Status = "cancelled";
                rescue.CancelReason = closeReason.DisplayText;
                rescue.CancelledAt = entity.ClosedAt;
            }
            await _sosRequestRepository.SaveChangesAsync(cancellationToken);
            if (_realtime is not null)
            {
                try
                {
                    await _realtime.PublishSosUpdatedAsync(
                        entity.SosRequestId,
                        entity.Status,
                        cancellationToken);
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    _logger?.LogWarning(
                        exception,
                        "SOS {SosRequestId} was closed, but its realtime update could not be published.",
                        entity.SosRequestId);
                }
            }
        }

        try
        {
            await _notificationService.QueueSosClosedAsync(
                requesterUserId,
                sosRequestId,
                entity.CloseReasonCode ?? closeReason.Code,
                entity.CloseReasonDetail ?? closeReason.DisplayText,
                activeSupporterIds,
                cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _logger?.LogWarning(
                exception,
                "SOS {SosRequestId} was closed, but its cancellation notification could not be queued.",
                sosRequestId);
        }

        return entity.ToCloseResponse();
    }

    private static (string Code, string? Detail, string Status, string DisplayText)
        NormalizeCloseReason(string? reasonCode, string? reasonDetail)
    {
        var code = reasonCode?.Trim().ToLowerInvariant();
        var detail = reasonDetail?.Trim();
        if (detail?.Length > 500)
            throw new ArgumentException("The SOS cancellation reason must not exceed 500 characters.");
        return code switch
        {
            "safe" => ("safe", null, "resolved", "The requester is safe and no longer needs support."),
            "accidental" => ("accidental", null, "false_alarm", "The SOS was activated accidentally."),
            "other" when !string.IsNullOrWhiteSpace(detail) =>
                ("other", detail, "cancelled", detail),
            "other" => throw new ArgumentException("Enter a reason when selecting Other."),
            _ => throw new ArgumentException("ReasonCode must be safe, accidental or other.")
        };
    }

    private async Task<(SosRequest Entity, bool Created)> CreateOrGetAsync(
        Guid requesterUserId,
        CreateSosRequest request,
        CancellationToken cancellationToken)
    {
        var existing = await _sosRequestRepository.GetByRequestIdAsync(
            request.ClientRequestId,
            cancellationToken);
        if (existing is not null)
        {
            EnsureSameRequester(existing, requesterUserId);
            return (existing, false);
        }

        return await CreateNewAsync(
            requesterUserId,
            request,
            cancellationToken);
    }

    private async Task<(SosRequest Entity, bool Created)> CreateNewAsync(
        Guid requesterUserId,
        CreateSosRequest request,
        CancellationToken cancellationToken)
    {
        var triggeredAt = request.TriggeredAt?.UtcDateTime ?? DateTime.UtcNow;
        var locationCapturedAt =
            request.LocationCapturedAt?.UtcDateTime ?? triggeredAt;
        var settingsSnapshot = request.SettingsSnapshot is
        {
            ValueKind: System.Text.Json.JsonValueKind.Object
        }
            ? request.SettingsSnapshot.Value.GetRawText()
            : "{}";

        var entity = new SosRequest
        {
            SosRequestId = request.ClientRequestId,
            RequesterUserId = requesterUserId,
            MessageSnapshot = request.MessageSnapshot.Trim(),
            SettingsSnapshot = settingsSnapshot,
            Location = new Point(request.Longitude, request.Latitude)
            {
                SRID = 4326
            },
            LocationCapturedAt = locationCapturedAt,
            LocationAccuracyM = request.LocationAccuracyM,
            DangerLevel = request.DangerLevel.ToLowerInvariant(),
            Status = "pending",
            TriggeredAt = triggeredAt
        };

        var result = await _sosRequestRepository.AddIdempotentAsync(
            entity,
            cancellationToken);
        EnsureSameRequester(result.Entity, requesterUserId);
        return result;
    }

    private static void EnsureSameRequester(
        SosRequest entity,
        Guid requesterUserId)
    {
        if (entity.RequesterUserId != requesterUserId)
        {
            throw new InvalidOperationException(
                "The SOS request ID is already owned by another user.");
        }
    }

    private static bool ReadAudienceSetting(
        string settingsSnapshot,
        string propertyName,
        bool fallback)
    {
        try
        {
            using var document = JsonDocument.Parse(settingsSnapshot);
            if (document.RootElement.ValueKind != JsonValueKind.Object ||
                !document.RootElement.TryGetProperty(propertyName, out var value))
            {
                return fallback;
            }

            return value.ValueKind == JsonValueKind.True;
        }
        catch (JsonException)
        {
            return fallback;
        }
    }

    private async Task<MapAudience> BuildMapAudienceAsync(
        Guid actorId,
        string loginType,
        string role,
        CancellationToken cancellationToken)
    {
        var isUser = string.Equals(
            loginType,
            AuthConstants.UserLoginType,
            StringComparison.OrdinalIgnoreCase);
        var isSupporter = isUser &&
            string.Equals(role, "Supporter", StringComparison.OrdinalIgnoreCase);
        var supporterAccountIsActive = false;
        if (isSupporter)
        {
            var supporter = await _userRepository.GetByIdAsync([actorId], cancellationToken);
            supporterAccountIsActive = supporter is not null &&
                string.Equals(supporter.Status, "active", StringComparison.OrdinalIgnoreCase) &&
                string.Equals(supporter.SupporterStatus, "active", StringComparison.OrdinalIgnoreCase);
        }

        var isDispatcher =
            string.Equals(loginType, AuthConstants.StaffLoginType, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(role, "Dispatcher", StringComparison.OrdinalIgnoreCase);
        var circleParticipants = isUser
            ? await _safetyCircleRepository.GetAcceptedParticipantUserIdsAsync(
                actorId,
                cancellationToken)
            : new HashSet<Guid>();

        return new MapAudience(
            actorId,
            isUser,
            supporterAccountIsActive,
            isDispatcher,
            circleParticipants);
    }

    private static bool CanViewOnMap(SosRequest request, MapAudience audience) =>
        (audience.IsUser && request.RequesterUserId == audience.ActorId) ||
        ((audience.IsDispatcher ||
            (audience.SupporterAccountIsActive && request.RescueRequests.Any(rescue =>
                rescue.SupporterUserId == audience.ActorId &&
                rescue.Status is "accepted" or "en_route" or "arrived" or "reserved"))) &&
            ReadAudienceSetting(
                request.SettingsSnapshot,
                "notifyContacts",
                request.RequesterUser.NotifyContacts)) ||
        (audience.CircleParticipants.Contains(request.RequesterUserId) &&
            ReadAudienceSetting(
                request.SettingsSnapshot,
                "notifySafetyCircle",
                request.RequesterUser.NotifySafetyCircle));

    private static bool IsActiveMapRequest(SosRequest request) =>
        request.Status is "pending" or "active" or "pending_confirmation";

    private static ActiveSosMapResponse ToActiveMapResponse(SosRequest request)
    {
        var location = request.LastLocation ?? request.Location;
        var capturedAt = request.LastLocationCapturedAt ?? request.LocationCapturedAt;
        return new ActiveSosMapResponse
        {
            SosRequestId = request.SosRequestId,
            RequesterUserId = request.RequesterUserId,
            RequesterName = request.RequesterUser.FullName,
            Latitude = location.Y,
            Longitude = location.X,
            LocationAccuracyM = request.LocationAccuracyM,
            LocationCapturedAt = new DateTimeOffset(
                DateTime.SpecifyKind(capturedAt, DateTimeKind.Utc)),
            DangerLevel = request.DangerLevel,
            Status = request.Status,
            ProgressStage = RescueProgressStage(request),
            AcceptedSupporterCount = request.RescueRequests.Count(rescue =>
                rescue.Status == "accepted" || rescue.Status == "en_route" ||
                rescue.Status == "arrived" || rescue.Status == "reserved" ||
                rescue.Status == "completed"),
            TriggeredAt = new DateTimeOffset(
                DateTime.SpecifyKind(request.TriggeredAt, DateTimeKind.Utc))
        };
    }

    private static string RescueProgressStage(SosRequest request)
    {
        if (request.Status is "resolved" or "completed" or "closed" or "cancelled")
            return "resolved";
        var primaryAssignments = request.RescueRequests
            .Where(rescue => rescue.AdditionalRescueRequestId == null);
        if (primaryAssignments.Any(rescue =>
                rescue.Status is "arrived" or "reserved" or "pending_review" or "completed"))
            return "assisting";
        if (primaryAssignments.Any(rescue =>
                rescue.Status is "accepted" or "en_route"))
            return "on_the_way";
        return "triggered";
    }

    private static DateTimeOffset ToOffset(DateTime value) => new(
        DateTime.SpecifyKind(value, DateTimeKind.Utc));

    private static DateTimeOffset? ToOffset(DateTime? value) =>
        value.HasValue ? ToOffset(value.Value) : null;

    private sealed record MapAudience(
        Guid ActorId,
        bool IsUser,
        bool SupporterAccountIsActive,
        bool IsDispatcher,
        IReadOnlySet<Guid> CircleParticipants);

}
