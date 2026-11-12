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
    private readonly IAutomatedViolationDetectionService? _automatedViolationDetection;
    private readonly ILogger<SosRequestService> _logger;
    private readonly ISosDispatchService? _sosDispatchService;

    public SosRequestService(
        ISosRequestRepository sosRequestRepository,
        IUserRepository userRepository,
        INotificationService notificationService,
        ISafetyCircleRepository safetyCircleRepository,
        IAutomatedViolationDetectionService? automatedViolationDetection = null,
        ILogger<SosRequestService>? logger = null,
        ISosDispatchService? sosDispatchService = null)
    {
        _sosRequestRepository = sosRequestRepository;
        _userRepository = userRepository;
        _notificationService = notificationService;
        _safetyCircleRepository = safetyCircleRepository;
        _automatedViolationDetection = automatedViolationDetection;
        _logger = logger ?? NullLogger<SosRequestService>.Instance;
        _sosDispatchService = sosDispatchService;
    }

    public async Task<IReadOnlyList<ActiveSosMapResponse>> GetActiveForMapAsync(
        Guid actorId,
        string loginType,
        string role,
        CancellationToken cancellationToken = default)
    {
        if (actorId == Guid.Empty) throw new ArgumentException(null, nameof(actorId));

        var isUser = string.Equals(
            loginType,
            AuthConstants.UserLoginType,
            StringComparison.OrdinalIgnoreCase);
        var isSupporter = isUser && string.Equals(role, "Supporter", StringComparison.OrdinalIgnoreCase);
        var supporterIsAvailable = false;
        if (isSupporter)
        {
            var supporter = await _userRepository.GetByIdAsync([actorId], cancellationToken);
            supporterIsAvailable = supporter is not null && supporter.IsAvailableForSupport &&
                string.Equals(supporter.Status, "active", StringComparison.OrdinalIgnoreCase) &&
                string.Equals(supporter.SupporterStatus, "active", StringComparison.OrdinalIgnoreCase);
        }
        var canSeeSupporterAudience = supporterIsAvailable ||
            (string.Equals(loginType, AuthConstants.StaffLoginType, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(role, "Dispatcher", StringComparison.OrdinalIgnoreCase));
        var circleParticipants = isUser
            ? await _safetyCircleRepository.GetAcceptedParticipantUserIdsAsync(
                actorId,
                cancellationToken)
            : new HashSet<Guid>();

        var activeRequests = await _sosRequestRepository.GetActiveAsync(cancellationToken);
        return activeRequests
            .Where(request =>
                (isUser && request.RequesterUserId == actorId) ||
                (canSeeSupporterAudience && ReadAudienceSetting(
                    request.SettingsSnapshot,
                    "notifyContacts",
                    request.RequesterUser.NotifyContacts)) ||
                (circleParticipants.Contains(request.RequesterUserId) && ReadAudienceSetting(
                    request.SettingsSnapshot,
                    "notifySafetyCircle",
                    request.RequesterUser.NotifySafetyCircle)))
            .Select(ToActiveMapResponse)
            .ToList();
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
        if (result.Created && _automatedViolationDetection is not null)
        {
            try
            {
                await _automatedViolationDetection.EvaluateSosCreatedAsync(
                    requesterUserId,
                    result.Entity.SosRequestId,
                    result.Entity.TriggeredAt,
                    cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                // Detection must never block delivery of a real emergency request.
                _logger.LogError(
                    exception,
                    "Automatic SOS violation detection failed for request {SosRequestId}.",
                    result.Entity.SosRequestId);
            }
        }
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

        return result.Entity.ToCreateResponse(result.Created);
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

        if (!string.Equals(entity.Status, "resolved", StringComparison.OrdinalIgnoreCase))
        {
            entity.Status = "resolved";
            entity.ClosedAt = (request.ClosedAt ?? DateTimeOffset.UtcNow).UtcDateTime;
            await _sosRequestRepository.SaveChangesAsync(cancellationToken);
        }

        return entity.ToCloseResponse();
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
            TriggeredAt = new DateTimeOffset(
                DateTime.SpecifyKind(request.TriggeredAt, DateTimeKind.Utc))
        };
    }

}
