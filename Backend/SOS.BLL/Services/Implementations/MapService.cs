using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SOS.BLL.Services.Interfaces;
using SOS.BLL.Mappings;
using SOS.BLL.Exceptions;
using SOS.BLL.Options;
using SOS.DAL.ExternalServices.Interfaces;
using SOS.BLL.DTOs.Map;
using SOS.DAL.ExternalServices.Models;
using SOS.DAL.Repositories.Interfaces;
using SOS.DAL.Repositories.Models;
using SOS.Shared.Constants;
using SOS.Shared.Exceptions;

namespace SOS.BLL.Services.Implementations;

public sealed class MapService : IMapService
{
    private readonly IMapProviderConfiguration _providerConfiguration;
    private readonly IMapPlacesClient _mapPlacesClient;
    private readonly ICheckpointRepository? _checkpointRepository;
    private readonly IEvidenceFileStorage? _fileStorage;
    private readonly TimeProvider _timeProvider;
    private readonly ICheckpointRealtimePublisher? _realtimePublisher;
    private readonly IDangerousRouteRepository? _dangerousRouteRepository;
    private readonly IDangerousRouteRealtimePublisher? _dangerousRouteRealtimePublisher;
    private readonly IMapSafetyVerificationRepository? _safetyVerificationRepository;
    private readonly IDangerZoneRepository? _dangerZoneRepository;
    private readonly IDangerZoneImageStorage? _dangerZoneImageStorage;
    private readonly IDangerZoneRealtimePublisher? _dangerZoneRealtimePublisher;
    private readonly IMapDirectionsClient? _mapDirectionsClient;
    private readonly ISafeRouteRecommendationService? _safeRouteRecommendationService;
    private readonly IMapModerationNotifier? _mapModerationNotifier;
    private readonly IMapAiAnalysisService? _mapAiAnalysisService;
    private readonly ILogger<MapService>? _logger;
    private readonly MapSubmissionLimitOptions _submissionLimits;

    private static readonly HashSet<string> RiskLevels =
        new(StringComparer.OrdinalIgnoreCase) { "unknown", "low", "medium", "high", "critical" };
    private static readonly HashSet<string> Statuses =
        new(StringComparer.OrdinalIgnoreCase) { "pending", "approved", "rejected", "archived" };
    private const double MaximumCreationDistanceMeters = 200;
    private const double MaximumSafetyVerificationDistanceMeters = 10;
    private const int MinimumDecisiveSafetyResponses = 3;
    private const int MinimumDangerousExtensionResponses = 2;
    private const double SafeArchiveRatio = 2d / 3d;
    private const double DangerousExtensionRatio = 2d / 3d;
    private static readonly TimeSpan CheckpointDangerExtension = TimeSpan.FromHours(6);
    private static readonly TimeSpan DangerousRouteExtension = TimeSpan.FromHours(12);
    private static readonly TimeSpan DangerZoneExtension = TimeSpan.FromHours(12);
    private const long MaximumImageSizeBytes = 10 * 1024 * 1024;

    public MapService(
        IMapProviderConfiguration providerConfiguration,
        IMapPlacesClient mapPlacesClient,
        ICheckpointRepository? checkpointRepository = null,
        IEvidenceFileStorage? fileStorage = null,
        TimeProvider? timeProvider = null,
        ICheckpointRealtimePublisher? realtimePublisher = null,
        IDangerousRouteRepository? dangerousRouteRepository = null,
        IDangerousRouteRealtimePublisher? dangerousRouteRealtimePublisher = null,
        IMapSafetyVerificationRepository? safetyVerificationRepository = null,
        IDangerZoneRepository? dangerZoneRepository = null,
        IDangerZoneImageStorage? dangerZoneImageStorage = null,
        IDangerZoneRealtimePublisher? dangerZoneRealtimePublisher = null,
        IMapDirectionsClient? mapDirectionsClient = null,
        ISafeRouteRecommendationService? safeRouteRecommendationService = null,
        IMapModerationNotifier? mapModerationNotifier = null,
        ILogger<MapService>? logger = null,
        IOptions<MapSubmissionLimitOptions>? submissionLimits = null,
        IMapAiAnalysisService? mapAiAnalysisService = null)
    {
        _providerConfiguration = providerConfiguration;
        _mapPlacesClient = mapPlacesClient;
        _checkpointRepository = checkpointRepository;
        _fileStorage = fileStorage;
        _timeProvider = timeProvider ?? TimeProvider.System;
        _realtimePublisher = realtimePublisher;
        _dangerousRouteRepository = dangerousRouteRepository;
        _dangerousRouteRealtimePublisher = dangerousRouteRealtimePublisher;
        _safetyVerificationRepository = safetyVerificationRepository;
        _dangerZoneRepository = dangerZoneRepository;
        _dangerZoneImageStorage = dangerZoneImageStorage;
        _dangerZoneRealtimePublisher = dangerZoneRealtimePublisher;
        _mapDirectionsClient = mapDirectionsClient;
        _safeRouteRecommendationService = safeRouteRecommendationService;
        _mapModerationNotifier = mapModerationNotifier;
        _mapAiAnalysisService = mapAiAnalysisService;
        _logger = logger;
        _submissionLimits = submissionLimits?.Value ?? new MapSubmissionLimitOptions();
    }

    public Task<MapAiAnalysisResponse> GetMapAiAnalysisAsync(
        string targetType,
        Guid targetId,
        CancellationToken cancellationToken = default) =>
        (_mapAiAnalysisService
            ?? throw new InvalidOperationException("Map AI analysis service is unavailable."))
        .GetOrAnalyzeAsync(targetType, targetId, cancellationToken);

    public async Task<IReadOnlyList<DangerZoneResponse>> GetDangerZonesAsync(
        bool includeUnapproved = false,
        CancellationToken cancellationToken = default)
    {
        var zones = await DangerZoneRepository.GetVisibleAsync(includeUnapproved, cancellationToken);
        return zones.Select(ToResponse).ToArray();
    }

    public async Task<DangerZoneResponse?> GetDangerZoneAsync(
        Guid zoneId,
        bool includeUnapproved = false,
        CancellationToken cancellationToken = default)
    {
        if (zoneId == Guid.Empty) return null;
        var zone = await DangerZoneRepository.GetDetailAsync(zoneId, includeUnapproved, cancellationToken);
        return zone is null ? null : ToResponse(zone);
    }

    public async Task<DangerZoneResponse> CreateDangerZoneAsync(
        Guid staffId,
        CreateDangerZoneRequest request,
        Stream? image,
        string? imageFileName,
        string? imageContentType,
        long imageSizeBytes,
        CancellationToken cancellationToken = default)
    {
        if (staffId == Guid.Empty) throw new ArgumentException("A staff id is required.", nameof(staffId));
        ValidateRequiredDangerZoneImage(image, imageFileName, imageContentType, imageSizeBytes);
        var boundary = NormalizeDangerZoneBoundary(request.Boundary);
        ValidateDangerZone(request.ZoneName, request.Description, request.RiskLevel);
        var now = _timeProvider.GetUtcNow().UtcDateTime;
        var expiresAt = NormalizeExpiresAt(request.ExpiresAt, now);
        var zoneId = Guid.NewGuid();
        var zone = await DangerZoneRepository.CreateAsync(
            new SaveDangerZoneData(
                zoneId,
                request.ZoneName.Trim(),
                NormalizeDescription(request.Description),
                boundary,
                NormalizeRisk(request.RiskLevel),
                NormalizeStatus(request.Status),
                staffId,
                now,
                expiresAt),
            cancellationToken);
        try
        {
            await UploadDangerZoneImageAsync(
                zoneId, image, imageFileName, imageContentType, imageSizeBytes, cancellationToken);
        }
        catch
        {
            await DangerZoneRepository.DeleteAsync(zoneId, CancellationToken.None);
            throw;
        }
        var response = ToResponse(zone);
        await PublishDangerZoneChangedAsync(response, false, cancellationToken);
        return response;
    }

    public async Task<DangerZoneResponse> UpdateDangerZoneAsync(
        Guid zoneId,
        Guid staffId,
        UpdateDangerZoneRequest request,
        Stream? image,
        string? imageFileName,
        string? imageContentType,
        long imageSizeBytes,
        CancellationToken cancellationToken = default)
    {
        if (zoneId == Guid.Empty) throw new ArgumentException("A danger zone id is required.", nameof(zoneId));
        if (staffId == Guid.Empty) throw new ArgumentException("A staff id is required.", nameof(staffId));
        var previous = await DangerZoneRepository.GetDetailAsync(zoneId, true, cancellationToken);
        var boundary = NormalizeDangerZoneBoundary(request.Boundary);
        ValidateDangerZone(request.ZoneName, request.Description, request.RiskLevel);
        var now = _timeProvider.GetUtcNow().UtcDateTime;
        var expiresAt = NormalizeExpiresAt(request.ExpiresAt, now);
        var zone = await DangerZoneRepository.UpdateAsync(
            new SaveDangerZoneData(
                zoneId,
                request.ZoneName.Trim(),
                NormalizeDescription(request.Description),
                boundary,
                NormalizeRisk(request.RiskLevel),
                NormalizeStatus(request.Status),
                staffId,
                now,
                expiresAt),
            cancellationToken);
        if (zone is null) throw new KeyNotFoundException();
        await UploadDangerZoneImageAsync(
            zoneId, image, imageFileName, imageContentType, imageSizeBytes, cancellationToken);
        var response = ToResponse(zone);
        await PublishDangerZoneChangedAsync(
            response,
            IsPublicDangerZone(previous?.Status, previous?.ExpiresAt),
            cancellationToken);
        return response;
    }

    public async Task<bool> DeleteDangerZoneAsync(
        Guid zoneId,
        CancellationToken cancellationToken = default)
    {
        if (zoneId == Guid.Empty) return false;
        var previous = await DangerZoneRepository.GetDetailAsync(zoneId, true, cancellationToken);
        if (!await DangerZoneRepository.DeleteAsync(zoneId, cancellationToken)) return false;
        await DangerZoneImageStorage.DeleteAsync(zoneId, cancellationToken);
        if (_dangerZoneRealtimePublisher is not null)
        {
            await _dangerZoneRealtimePublisher.PublishDeletedAsync(
                zoneId,
                IsPublicDangerZone(previous?.Status, previous?.ExpiresAt),
                cancellationToken);
        }
        return true;
    }

    public async Task<CheckpointImageResponse?> GetDangerZoneImageAsync(
        Guid zoneId,
        bool includeUnapproved = false,
        CancellationToken cancellationToken = default)
    {
        if (zoneId == Guid.Empty) return null;
        if (await DangerZoneRepository.GetDetailAsync(zoneId, includeUnapproved, cancellationToken) is null)
            return null;
        var image = await DangerZoneImageStorage.DownloadAsync(zoneId, cancellationToken);
        return image is null ? null : new CheckpointImageResponse(image.Bytes, image.ContentType);
    }

    public MapProviderConfigurationResponse GetProviderConfiguration()
    {
        var configuration = _providerConfiguration.GetConfiguration();
        return configuration.ToResponse();
    }

    public async Task<IReadOnlyList<MapPlaceSuggestionResponse>> SearchPlacesAsync(
        string? query,
        CancellationToken cancellationToken = default)
    {
        var normalizedQuery = query?.Trim();
        if (string.IsNullOrWhiteSpace(normalizedQuery) || normalizedQuery.Length < 2)
        {
            return [];
        }

        // SearchBox references contain a session token and must not be cached by BLL.
        var results = await _mapPlacesClient.SearchAsync(normalizedQuery, cancellationToken);
        return results.Select(place => place.ToResponse()).ToArray();
    }

    public async Task<MapPlaceDetailResponse?> GetPlaceDetailAsync(
        string? refId,
        CancellationToken cancellationToken = default)
    {
        var normalizedRefId = refId?.Trim();
        if (string.IsNullOrWhiteSpace(normalizedRefId))
        {
            throw new ArgumentException("Place id is required.", nameof(refId));
        }

        // The result may contain temporary Mapbox data, so BLL must not cache it.
        var result = await _mapPlacesClient.GetDetailAsync(normalizedRefId, cancellationToken);
        return result?.ToResponse();
    }

    public async Task<MapPlaceDetailResponse?> ReverseGeocodeAsync(
        double latitude,
        double longitude,
        CancellationToken cancellationToken = default)
    {
        ValidateCoordinate(latitude, longitude, "location");
        var result = await _mapPlacesClient.ReverseGeocodeAsync(
            latitude,
            longitude,
            cancellationToken);
        return result?.ToResponse();
    }

    public async Task<MapDirectionsResponse?> GetDirectionsAsync(
        MapDirectionsRequest request,
        CancellationToken cancellationToken = default)
    {
        var result = await GetRouteAsync(request, cancellationToken);
        return result is null
            ? null
            : result.Value.Route.ToResponse(result.Value.Profile, result.Value.CalculatedAt);
    }

    public async Task<SafeMapDirectionsResponse?> GetSafeDirectionsAsync(
        MapDirectionsRequest request,
        CancellationToken cancellationToken = default)
    {
        var profile = ValidateDirectionsRequest(request);
        var routes = await MapDirectionsClient.GetRoutesAsync(
            request.OriginLatitude,
            request.OriginLongitude,
            request.DestinationLatitude,
            request.DestinationLongitude,
            profile,
            cancellationToken);
        if (routes.Count == 0) return null;
        if (_safeRouteRecommendationService is null)
            throw new ExternalServiceUnavailableException("Safe route recommendation is not configured.");

        var recommendation = await _safeRouteRecommendationService.RecommendAsync(
            routes,
            cancellationToken);
        var calculatedAt = _timeProvider.GetUtcNow();
        return new SafeMapDirectionsResponse(
            recommendation.RecommendedRouteId,
            recommendation.Reason,
            recommendation.Routes
                .Select(candidate => new SafeMapRouteResponse(
                    candidate.RouteId,
                    candidate.IsRecommended,
                    candidate.Route.ToResponse(profile, calculatedAt),
                    candidate.RiskAssessment,
                    candidate.AdditionalDurationSeconds,
                    candidate.AdditionalDistanceMeters))
                .ToArray());
    }

    private async Task<(MapDirectionData Route, string Profile, DateTimeOffset CalculatedAt)?> GetRouteAsync(
        MapDirectionsRequest request,
        CancellationToken cancellationToken)
    {
        var profile = ValidateDirectionsRequest(request);
        var route = await MapDirectionsClient.GetRouteAsync(
            request.OriginLatitude,
            request.OriginLongitude,
            request.DestinationLatitude,
            request.DestinationLongitude,
            profile,
            cancellationToken);
        return route is null
            ? null
            : (route, profile, _timeProvider.GetUtcNow());
    }

    private static string ValidateDirectionsRequest(MapDirectionsRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        static bool IsValidCoordinate(double latitude, double longitude) =>
            double.IsFinite(latitude)
            && double.IsFinite(longitude)
            && latitude is >= -90 and <= 90
            && longitude is >= -180 and <= 180;

        if (!IsValidCoordinate(request.OriginLatitude, request.OriginLongitude)
            || !IsValidCoordinate(request.DestinationLatitude, request.DestinationLongitude))
        {
            throw new ArgumentException("Invalid route coordinates.", nameof(request));
        }

        var profile = request.Profile?.Trim().ToLowerInvariant();
        if (profile != "driving")
            throw new ArgumentException("Only the driving profile is currently supported.", nameof(request));

        if (DistanceMeters(
                request.OriginLatitude,
                request.OriginLongitude,
                request.DestinationLatitude,
                request.DestinationLongitude) < 10)
        {
            throw new ArgumentException(
                "Origin and destination must be different locations.", nameof(request));
        }

        return profile;
    }

    public async Task<IReadOnlyList<CheckpointResponse>> GetCheckpointsAsync(
        bool includeUnapproved = false,
        CancellationToken cancellationToken = default)
    {
        var checkpoints = await Repository.GetVisibleAsync(includeUnapproved, cancellationToken);
        if (includeUnapproved)
            checkpoints = checkpoints
                .Where(item => string.Equals(item.Visibility, "public", StringComparison.OrdinalIgnoreCase))
                .ToArray();
        return checkpoints.Select(item => ToResponse(item)).ToArray();
    }

    public async Task<CheckpointResponse?> GetCheckpointAsync(
        Guid checkpointId,
        bool includeUnapproved = false,
        CancellationToken cancellationToken = default)
    {
        if (checkpointId == Guid.Empty) return null;
        var checkpoint = await Repository.GetDetailAsync(
            checkpointId,
            includeUnapproved,
            cancellationToken);
        return checkpoint is null ? null : ToResponse(checkpoint);
    }

    public async Task<IReadOnlyList<CheckpointResponse>> GetOwnedCheckpointsAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty) throw new ArgumentException("A user id is required.", nameof(userId));
        var checkpoints = await Repository.GetOwnedByUserAsync(userId, cancellationToken);
        return checkpoints.Select(item => ToResponse(item, userId)).ToArray();
    }

    public async Task<CheckpointResponse> CreateCheckpointAsync(
        Guid userId,
        CreateCheckpointRequest request,
        Stream image,
        string imageFileName,
        string? imageContentType,
        long imageSizeBytes,
        CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty) throw new ArgumentException("A user id is required.", nameof(userId));
        if (request.ClientRequestId == Guid.Empty)
            throw new ArgumentException("A client request id is required.", nameof(request));
        ValidateCommon(request.CheckpointName, request.Latitude, request.Longitude, request.RiskLevel);
        var visibility = NormalizeVisibility(request.Visibility);
        var initialStatus = visibility == "private" && !request.RequiresReview ? "approved" : "pending";
        var now = _timeProvider.GetUtcNow().UtcDateTime;
        var expiresAt = NormalizeExpiresAt(request.ExpiresAt, now);
        ValidateCoordinate(request.CurrentLatitude, request.CurrentLongitude, "current location");
        if (DistanceMeters(
                request.CurrentLatitude,
                request.CurrentLongitude,
                request.Latitude,
                request.Longitude) > MaximumCreationDistanceMeters)
            throw new ArgumentException("You must be within 200 metres of the checkpoint location.", nameof(request));
        if (imageSizeBytes is <= 0 or > MaximumImageSizeBytes)
            throw new ArgumentException("A checkpoint photo up to 10 MB is required.", nameof(image));

        var existing = await Repository.GetByClientRequestIdAsync(
            request.ClientRequestId,
            cancellationToken);
        if (existing is not null)
        {
            if (existing.CreatedByAppUserId != userId)
                throw new InvalidOperationException("The client request id is already in use.");
            return ToResponse(existing);
        }

        await EnsureSubmissionAllowedAsync(
            userId,
            "checkpoint",
            visibility,
            now,
            cancellationToken);

        var stored = await FileStorage.UploadAsync(
            userId,
            image,
            imageFileName,
            imageContentType,
            imageSizeBytes,
            cancellationToken);
        if (!string.Equals(stored.MediaType, "image", StringComparison.Ordinal))
        {
            await FileStorage.DeleteAsync(userId, stored.FileName, cancellationToken);
            throw new ArgumentException("The checkpoint attachment must be an image.", nameof(image));
        }

        var checkpointData = new CreateCheckpointData(
            Guid.CreateVersion7(),
            request.ClientRequestId,
            request.CheckpointName.Trim(),
            NormalizeDescription(request.Description),
            request.Latitude,
            request.Longitude,
            NormalizeRisk(request.RiskLevel),
            initialStatus,
            stored.FileName,
            userId,
            userId,
            null,
            null,
            now,
            now,
            visibility,
            expiresAt);
        CheckpointData checkpoint;
        try
        {
            checkpoint = await Repository.CreateAsync(checkpointData, cancellationToken);
        }
        catch
        {
            await FileStorage.DeleteAsync(userId, stored.FileName, CancellationToken.None);
            throw;
        }
        var response = ToResponse(checkpoint, userId);
        await PublishChangedAsync(response, false, userId, cancellationToken);
        if (initialStatus == "pending")
            await NotifyMapModerationRequestAsync(
                userId,
                NotificationConstants.CheckpointTarget,
                checkpoint.CheckpointId,
                checkpoint.CheckpointName,
                "create",
                cancellationToken);
        return response;
    }

    public async Task<CheckpointResponse> CreateManagedCheckpointAsync(
        Guid staffId,
        CreateManagedCheckpointRequest request,
        Stream? image,
        string? imageFileName,
        string? imageContentType,
        long imageSizeBytes,
        CancellationToken cancellationToken = default)
    {
        if (staffId == Guid.Empty) throw new ArgumentException("A staff id is required.", nameof(staffId));
        if (image is null)
            throw new ArgumentException(
                "A checkpoint photo up to 10 MB is required.",
                nameof(image));
        ValidateCommon(request.CheckpointName, request.Latitude, request.Longitude, request.RiskLevel);
        var status = NormalizeStatus(request.Status);
        var visibility = NormalizeVisibility(request.Visibility);
        var now = _timeProvider.GetUtcNow().UtcDateTime;
        var expiresAt = NormalizeExpiresAt(request.ExpiresAt, now);
        var storedImage = (await UploadOptionalCheckpointImageAsync(
            staffId,
            image,
            imageFileName,
            imageContentType,
            imageSizeBytes,
            cancellationToken))!;
        var checkpointData = new CreateCheckpointData(
            Guid.CreateVersion7(),
            null,
            request.CheckpointName.Trim(),
            NormalizeDescription(request.Description),
            request.Latitude,
            request.Longitude,
            NormalizeRisk(request.RiskLevel),
            status,
            storedImage.FileName,
            staffId,
            null,
            staffId,
            status == "pending" ? null : staffId,
            now,
            now,
            visibility,
            expiresAt);
        CheckpointData checkpoint;
        try
        {
            checkpoint = await Repository.CreateAsync(checkpointData, cancellationToken);
        }
        catch
        {
            await FileStorage.DeleteAsync(staffId, storedImage.FileName, CancellationToken.None);
            throw;
        }
        var response = ToResponse(checkpoint);
        await PublishChangedAsync(response, false, null, cancellationToken);
        return response;
    }

    public async Task<CheckpointResponse> UpdateCheckpointAsync(
        Guid checkpointId,
        Guid reviewerStaffId,
        UpdateCheckpointRequest request,
        Stream? image,
        string? imageFileName,
        string? imageContentType,
        long imageSizeBytes,
        CancellationToken cancellationToken = default)
    {
        ValidateCommon(request.CheckpointName, request.Latitude, request.Longitude, request.RiskLevel);
        var status = NormalizeStatus(request.Status);
        var visibility = NormalizeVisibility(request.Visibility);
        var now = _timeProvider.GetUtcNow().UtcDateTime;
        var expiresAt = NormalizeExpiresAt(request.ExpiresAt, now);
        var previous = await Repository.GetDetailAsync(
            checkpointId, true, cancellationToken) ?? throw new KeyNotFoundException();
        var storedImage = await UploadOptionalCheckpointImageAsync(
            reviewerStaffId,
            image,
            imageFileName,
            imageContentType,
            imageSizeBytes,
            cancellationToken);
        CheckpointUpdateResult result;
        try
        {
            result = await Repository.UpdateAsync(
                new UpdateCheckpointData(
                    checkpointId,
                    request.CheckpointName.Trim(),
                    NormalizeDescription(request.Description),
                    request.Latitude,
                    request.Longitude,
                    NormalizeRisk(request.RiskLevel),
                    status,
                    reviewerStaffId,
                    storedImage?.FileName,
                    storedImage is null ? null : reviewerStaffId,
                    now,
                    visibility,
                    expiresAt),
                cancellationToken) ?? throw new KeyNotFoundException();
        }
        catch
        {
            if (storedImage is not null)
                await FileStorage.DeleteAsync(reviewerStaffId, storedImage.FileName, CancellationToken.None);
            throw;
        }
        if (storedImage is not null
            && result.PreviousImageOwnerId is { } ownerId
            && result.PreviousImageFileName is { } fileName)
            await FileStorage.DeleteAsync(ownerId, fileName, cancellationToken);
        var response = ToResponse(result.Checkpoint);
        await PublishChangedAsync(
            response,
            result.WasPublic,
            result.Checkpoint.CreatedByAppUserId,
            cancellationToken);
        if (ShouldNotifyModerationResult(previous.Status, status)
            && result.Checkpoint.CreatedByAppUserId is { } recipientUserId)
        {
            await NotifyMapModerationResultAsync(
                reviewerStaffId,
                recipientUserId,
                NotificationConstants.CheckpointTarget,
                result.Checkpoint.CheckpointId,
                result.Checkpoint.CheckpointName,
                status == "approved",
                cancellationToken);
        }
        return response;
    }

    public async Task<CheckpointResponse> UpdateOwnedPrivateCheckpointAsync(
        Guid checkpointId,
        Guid userId,
        UpdateCheckpointRequest request,
        CancellationToken cancellationToken = default)
    {
        if (checkpointId == Guid.Empty) throw new ArgumentException("A checkpoint id is required.", nameof(checkpointId));
        if (userId == Guid.Empty) throw new ArgumentException("A user id is required.", nameof(userId));
        ValidateCommon(request.CheckpointName, request.Latitude, request.Longitude, request.RiskLevel);
        if (NormalizeVisibility(request.Visibility) != "private")
            throw new ArgumentException("A public checkpoint change requires map moderator approval.", nameof(request));

        var checkpoint = (await Repository.GetOwnedByUserAsync(userId, cancellationToken))
            .FirstOrDefault(item => item.CheckpointId == checkpointId)
            ?? throw new KeyNotFoundException();
          if (!string.Equals(checkpoint.Visibility, "private", StringComparison.OrdinalIgnoreCase))
              throw new ArgumentException("A published checkpoint change requires map moderator approval.", nameof(request));
        if (await Repository.GetPendingChangeRequestAsync(checkpointId, cancellationToken) is not null)
            throw new InvalidOperationException("This checkpoint already has a pending change request.");

        var now = _timeProvider.GetUtcNow().UtcDateTime;
        var result = await Repository.UpdateAsync(
            new UpdateCheckpointData(
                checkpointId,
                request.CheckpointName.Trim(),
                NormalizeDescription(request.Description),
                checkpoint.Latitude,
                checkpoint.Longitude,
                checkpoint.RiskLevel,
                "approved",
                null,
                null,
                null,
                now,
                "private",
                NormalizeExpiresAt(request.ExpiresAt, now)),
            cancellationToken) ?? throw new KeyNotFoundException();
        var response = ToResponse(result.Checkpoint, userId);
        await PublishChangedAsync(response, result.WasPublic, userId, cancellationToken);
        return response;
    }

    public async Task<bool> DeleteCheckpointAsync(
        Guid checkpointId,
        CancellationToken cancellationToken = default)
    {
        var result = await Repository.DeleteAsync(checkpointId, cancellationToken);
        if (result is null) return false;
        if (result.ImageOwnerId is { } ownerId && result.ImageFileName is { } fileName)
            await FileStorage.DeleteAsync(ownerId, fileName, cancellationToken);
        if (_realtimePublisher is not null)
        {
            await _realtimePublisher.PublishDeletedAsync(
                checkpointId,
                result.WasPublic,
                result.OwnerUserId,
                cancellationToken);
        }
        return true;
    }

    public async Task<bool> DeleteOwnedPrivateCheckpointAsync(
        Guid checkpointId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        if (checkpointId == Guid.Empty) throw new ArgumentException("A checkpoint id is required.", nameof(checkpointId));
        if (userId == Guid.Empty) throw new ArgumentException("A user id is required.", nameof(userId));
        var checkpoint = (await Repository.GetOwnedByUserAsync(userId, cancellationToken))
            .FirstOrDefault(item => item.CheckpointId == checkpointId)
            ?? throw new KeyNotFoundException();
        return string.Equals(checkpoint.Visibility, "private", StringComparison.OrdinalIgnoreCase)
            && await DeleteCheckpointAsync(checkpointId, cancellationToken);
    }

    public async Task<CheckpointChangeRequestResponse> CreateCheckpointChangeRequestAsync(
        Guid checkpointId,
        Guid userId,
        CreateCheckpointChangeRequest request,
        Stream? image,
        string? imageFileName,
        string? imageContentType,
        long imageSizeBytes,
        CancellationToken cancellationToken = default)
    {
        if (checkpointId == Guid.Empty) throw new ArgumentException("A checkpoint id is required.", nameof(checkpointId));
        if (userId == Guid.Empty) throw new ArgumentException("A user id is required.", nameof(userId));
        var checkpoint = await Repository.GetDetailAsync(checkpointId, true, cancellationToken)
            ?? throw new KeyNotFoundException();
        if (checkpoint.CreatedByAppUserId != userId)
            throw new UnauthorizedAccessException("Only the checkpoint creator can request this change.");
        if (!string.Equals(checkpoint.Status, "approved", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Only approved checkpoints can be changed or deleted.");
        if (await Repository.GetPendingChangeRequestAsync(checkpointId, cancellationToken) is not null)
            throw new InvalidOperationException("This checkpoint already has a pending change request.");

        var requestType = request.RequestType.Trim().ToLowerInvariant();
        if (requestType is not ("update" or "delete"))
            throw new ArgumentException("Checkpoint change type must be update or delete.", nameof(request));

        if (requestType == "update")
        {
            if (request.CheckpointName is null)
                throw new ArgumentException("Updated checkpoint details are required.", nameof(request));
            if (image is not null)
                throw new ArgumentException(
                    "Users can change checkpoint details, visibility, and expiry, but cannot replace the photo.",
                    nameof(image));
            if (string.IsNullOrWhiteSpace(request.CheckpointName) || request.CheckpointName.Trim().Length > 150)
                throw new ArgumentException("Checkpoint name must contain 1 to 150 characters.", nameof(request));
            _ = NormalizeDescription(request.Description);
            _ = NormalizeVisibility(request.Visibility ?? checkpoint.Visibility);
        }
        else if (image is not null)
        {
            throw new ArgumentException("A delete request cannot include a replacement image.", nameof(image));
        }

        var now = _timeProvider.GetUtcNow().UtcDateTime;
        var proposedVisibility = requestType == "update"
            ? NormalizeVisibility(request.Visibility ?? checkpoint.Visibility)
            : null;
        var proposedExpiresAt = requestType == "update"
            ? NormalizeExpiresAt(request.ExpiresAt, now)
            : null;
        var created = await Repository.CreateChangeRequestAsync(
            new CreateCheckpointChangeRequestData(
                Guid.CreateVersion7(),
                checkpointId,
                userId,
                requestType,
                requestType == "update" ? request.CheckpointName!.Trim() : null,
                requestType == "update" ? NormalizeDescription(request.Description) : null,
                requestType == "update" ? checkpoint.Latitude : null,
                requestType == "update" ? checkpoint.Longitude : null,
                requestType == "update" ? checkpoint.RiskLevel : null,
                null,
                null,
                now,
                proposedVisibility,
                proposedExpiresAt),
            cancellationToken);
        var response = ToChangeRequestResponse(created, userId);
        await PublishChangedAsync(
            response.Checkpoint,
            IsPublicMapItem(checkpoint.Status, checkpoint.Visibility, checkpoint.ExpiresAt, now),
            userId,
            cancellationToken);
        await NotifyMapModerationRequestAsync(
            userId,
            NotificationConstants.CheckpointTarget,
            checkpoint.CheckpointId,
            checkpoint.CheckpointName,
            requestType,
            cancellationToken);
        return response;
    }

    public async Task<IReadOnlyList<CheckpointChangeRequestResponse>> GetPendingCheckpointChangeRequestsAsync(
        CancellationToken cancellationToken = default)
    {
        var requests = await Repository.GetPendingChangeRequestsAsync(cancellationToken);
        return requests
            .Where(IsModeratorVisible)
            .Select(item => ToChangeRequestResponse(item))
            .ToArray();
    }

    public async Task<CheckpointChangeRequestResponse> ReviewCheckpointChangeRequestAsync(
        Guid changeRequestId,
        Guid reviewerStaffId,
        ReviewCheckpointChangeRequest request,
        CancellationToken cancellationToken = default)
    {
        if (changeRequestId == Guid.Empty)
            throw new ArgumentException("A change request id is required.", nameof(changeRequestId));
        if (reviewerStaffId == Guid.Empty)
            throw new ArgumentException("A reviewer id is required.", nameof(reviewerStaffId));
        var note = NormalizeReviewNote(request.ReviewNote);
        var result = await Repository.ReviewChangeRequestAsync(
            changeRequestId,
            reviewerStaffId,
            request.Approved,
            note,
            _timeProvider.GetUtcNow().UtcDateTime,
            cancellationToken) ?? throw new KeyNotFoundException();

        if (result.ReplacedImageOwnerId is { } replacedOwner
            && result.ReplacedImageFileName is { } replacedFile)
            await FileStorage.DeleteAsync(replacedOwner, replacedFile, cancellationToken);
        if (result.DiscardedImageOwnerId is { } discardedOwner
            && result.DiscardedImageFileName is { } discardedFile)
            await FileStorage.DeleteAsync(discardedOwner, discardedFile, cancellationToken);
        if (request.Approved)
            await PublishChangedAsync(
                ToResponse(result.Checkpoint),
                result.WasPublic,
                result.Checkpoint.CreatedByAppUserId,
                cancellationToken);
        await NotifyMapModerationResultAsync(
            reviewerStaffId,
            result.Request.RequestedByAppUserId,
            NotificationConstants.CheckpointTarget,
            result.Checkpoint.CheckpointId,
            result.Checkpoint.CheckpointName,
            request.Approved,
            cancellationToken,
            note,
            result.Request.RequestType);
        return ToChangeRequestResponse(result.Request);
    }

    public async Task<CheckpointImageResponse?> GetCheckpointChangeRequestImageAsync(
        Guid changeRequestId,
        CancellationToken cancellationToken = default)
    {
        var request = await Repository.GetChangeRequestAsync(changeRequestId, cancellationToken);
        if (request?.ProposedImageOwnerId is not { } ownerId
            || request.ProposedImageFileName is not { } fileName)
            return null;
        var content = await FileStorage.DownloadAsync(ownerId, fileName, cancellationToken);
        return content is null ? null : new CheckpointImageResponse(content.Bytes, content.ContentType);
    }

    public async Task<CheckpointImageResponse?> GetCheckpointImageAsync(
        Guid checkpointId,
        bool includeUnapproved = false,
        Guid? requestingUserId = null,
        CancellationToken cancellationToken = default)
    {
        var checkpoint = await Repository.GetDetailAsync(
            checkpointId,
            includeUnapproved,
            cancellationToken);
        if (checkpoint is not null
            && string.Equals(checkpoint.Visibility, "private", StringComparison.OrdinalIgnoreCase)
            && checkpoint.CreatedByAppUserId != requestingUserId)
            checkpoint = null;
        if (checkpoint is null && requestingUserId is not null)
        {
            var owned = await Repository.GetDetailAsync(checkpointId, true, cancellationToken);
            if (owned?.CreatedByAppUserId == requestingUserId) checkpoint = owned;
        }
        if (checkpoint?.ImageOwnerId is not { } ownerId || checkpoint.ImageFileName is not { } fileName)
            return null;
        var content = await FileStorage.DownloadAsync(ownerId, fileName, cancellationToken);
        return content is null ? null : new CheckpointImageResponse(content.Bytes, content.ContentType);
    }

    public async Task<IReadOnlyList<DangerousRouteResponse>> GetDangerousRoutesAsync(
        bool includeUnapproved = false,
        CancellationToken cancellationToken = default)
    {
        var routes = await DangerousRouteRepository.GetVisibleAsync(includeUnapproved, cancellationToken);
        if (includeUnapproved)
            routes = routes
                .Where(item => string.Equals(item.Visibility, "public", StringComparison.OrdinalIgnoreCase))
                .ToArray();
        return routes.Select(item => ToResponse(item)).ToArray();
    }

    public async Task<DangerousRouteResponse?> GetDangerousRouteAsync(
        Guid routeId,
        bool includeUnapproved = false,
        CancellationToken cancellationToken = default)
    {
        if (routeId == Guid.Empty) return null;
        var route = await DangerousRouteRepository.GetDetailAsync(routeId, includeUnapproved, cancellationToken);
        return route is null ? null : ToResponse(route);
    }

    public async Task<IReadOnlyList<DangerousRouteResponse>> GetOwnedDangerousRoutesAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty) throw new ArgumentException("A user id is required.", nameof(userId));
        var routes = await DangerousRouteRepository.GetOwnedByUserAsync(userId, cancellationToken);
        return routes.Select(item => ToResponse(item, userId)).ToArray();
    }

    public async Task<DangerousRouteResponse> CreateDangerousRouteAsync(
        Guid userId,
        CreateDangerousRouteRequest request,
        Stream image,
        string imageFileName,
        string? imageContentType,
        long imageSizeBytes,
        CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty) throw new ArgumentException("A user id is required.", nameof(userId));
        ValidateDangerousRoute(request.RouteName, request.StartLatitude, request.StartLongitude,
            request.EndLatitude, request.EndLongitude, request.RiskLevel);
        var path = NormalizeDangerousRoutePath(request.PathCoordinates, request.StartLatitude,
            request.StartLongitude, request.EndLatitude, request.EndLongitude);
        var now = _timeProvider.GetUtcNow().UtcDateTime;
        var visibility = NormalizeVisibility(request.Visibility);
        var expiresAt = NormalizeExpiresAt(request.ExpiresAt, now);
        var initialStatus = visibility == "private" && !request.RequiresReview ? "approved" : "pending";
        await EnsureSubmissionAllowedAsync(
            userId,
            "dangerous_route",
            visibility,
            now,
            cancellationToken);
        var storedImage = await UploadRequiredDangerousRouteImageAsync(
            userId,
            image,
            imageFileName,
            imageContentType,
            imageSizeBytes,
            cancellationToken);
        DangerousRouteData route;
        try
        {
            route = await DangerousRouteRepository.CreateAsync(
                new CreateDangerousRouteData(
                    Guid.CreateVersion7(), request.RouteName.Trim(), NormalizeDescription(request.Description),
                    request.StartLatitude, request.StartLongitude, request.EndLatitude, request.EndLongitude,
                    path, NormalizeRisk(request.RiskLevel), initialStatus, userId, null, null,
                    storedImage.FileName, userId, now, now, expiresAt, visibility),
                cancellationToken);
        }
        catch
        {
            await FileStorage.DeleteAsync(userId, storedImage.FileName, CancellationToken.None);
            throw;
        }
        var response = ToResponse(route, userId);
        await PublishDangerousRouteChangedAsync(response, false, userId, cancellationToken);
        if (initialStatus == "pending")
            await NotifyMapModerationRequestAsync(
                userId,
                NotificationConstants.DangerousRouteTarget,
                route.RouteId,
                route.RouteName,
                "create",
                cancellationToken);
        return response;
    }

    public async Task<DangerousRouteResponse> CreateManagedDangerousRouteAsync(
        Guid staffId,
        CreateManagedDangerousRouteRequest request,
        Stream? image,
        string? imageFileName,
        string? imageContentType,
        long imageSizeBytes,
        CancellationToken cancellationToken = default)
    {
        if (staffId == Guid.Empty) throw new ArgumentException("A staff id is required.", nameof(staffId));
        if (image is null)
            throw new ArgumentException(
                "A dangerous route photo up to 10 MB is required.",
                nameof(image));
        ValidateDangerousRoute(request.RouteName, request.StartLatitude, request.StartLongitude,
            request.EndLatitude, request.EndLongitude, request.RiskLevel);
        var path = NormalizeDangerousRoutePath(request.PathCoordinates, request.StartLatitude,
            request.StartLongitude, request.EndLatitude, request.EndLongitude);
        var status = NormalizeStatus(request.Status);
        var now = _timeProvider.GetUtcNow().UtcDateTime;
        var visibility = NormalizeVisibility(request.Visibility);
        var expiresAt = NormalizeExpiresAt(request.ExpiresAt, now);
        var storedImage = await UploadRequiredDangerousRouteImageAsync(
            staffId, image, imageFileName ?? string.Empty, imageContentType,
            imageSizeBytes, cancellationToken);
        DangerousRouteData route;
        try
        {
            route = await DangerousRouteRepository.CreateAsync(
                new CreateDangerousRouteData(
                    Guid.CreateVersion7(), request.RouteName.Trim(), NormalizeDescription(request.Description),
                    request.StartLatitude, request.StartLongitude, request.EndLatitude, request.EndLongitude,
                    path, NormalizeRisk(request.RiskLevel), status, null, staffId,
                    status == "pending" ? null : staffId,
                    storedImage.FileName, staffId,
                    now, now, expiresAt, visibility),
                cancellationToken);
        }
        catch
        {
            await FileStorage.DeleteAsync(staffId, storedImage.FileName, CancellationToken.None);
            throw;
        }
        var response = ToResponse(route);
        await PublishDangerousRouteChangedAsync(response, false, null, cancellationToken);
        return response;
    }

    public async Task<DangerousRouteResponse> UpdateDangerousRouteAsync(
        Guid routeId,
        Guid reviewerStaffId,
        UpdateDangerousRouteRequest request,
        Stream? image,
        string? imageFileName,
        string? imageContentType,
        long imageSizeBytes,
        CancellationToken cancellationToken = default)
    {
        if (routeId == Guid.Empty) throw new ArgumentException("A dangerous route id is required.", nameof(routeId));
        if (reviewerStaffId == Guid.Empty) throw new ArgumentException("A staff id is required.", nameof(reviewerStaffId));
        ValidateDangerousRoute(request.RouteName, request.StartLatitude, request.StartLongitude,
            request.EndLatitude, request.EndLongitude, request.RiskLevel);
        var path = NormalizeDangerousRoutePath(request.PathCoordinates, request.StartLatitude,
            request.StartLongitude, request.EndLatitude, request.EndLongitude);
        var now = _timeProvider.GetUtcNow().UtcDateTime;
        var visibility = NormalizeVisibility(request.Visibility);
        var expiresAt = NormalizeExpiresAt(request.ExpiresAt, now);
        var status = NormalizeStatus(request.Status);
        var previous = await DangerousRouteRepository.GetDetailAsync(
            routeId, true, cancellationToken) ?? throw new KeyNotFoundException();
        var storedImage = await UploadOptionalDangerousRouteImageAsync(
            reviewerStaffId, image, imageFileName, imageContentType, imageSizeBytes, cancellationToken);
        DangerousRouteUpdateResult result;
        try
        {
            result = await DangerousRouteRepository.UpdateAsync(
                new UpdateDangerousRouteData(
                    routeId, request.RouteName.Trim(), NormalizeDescription(request.Description),
                    request.StartLatitude, request.StartLongitude, request.EndLatitude, request.EndLongitude,
                    path, NormalizeRisk(request.RiskLevel), status, reviewerStaffId,
                    storedImage?.FileName, storedImage is null ? null : reviewerStaffId,
                    now, expiresAt, visibility),
                cancellationToken) ?? throw new KeyNotFoundException();
        }
        catch
        {
            if (storedImage is not null)
                await FileStorage.DeleteAsync(reviewerStaffId, storedImage.FileName, CancellationToken.None);
            throw;
        }
        if (storedImage is not null
            && result.PreviousImageOwnerId is { } previousOwnerId
            && result.PreviousImageFileName is { } previousFileName)
            await FileStorage.DeleteAsync(previousOwnerId, previousFileName, cancellationToken);
        var response = ToResponse(result.Route);
        await PublishDangerousRouteChangedAsync(
            response,
            result.WasPublic,
            result.Route.CreatedByAppUserId,
            cancellationToken);
        if (ShouldNotifyModerationResult(previous.Status, status)
            && result.Route.CreatedByAppUserId is { } recipientUserId)
        {
            await NotifyMapModerationResultAsync(
                reviewerStaffId,
                recipientUserId,
                NotificationConstants.DangerousRouteTarget,
                result.Route.RouteId,
                result.Route.RouteName,
                status == "approved",
                cancellationToken);
        }
        return response;
    }

    public async Task<DangerousRouteResponse> UpdateOwnedPrivateDangerousRouteAsync(
        Guid routeId,
        Guid userId,
        UpdateDangerousRouteRequest request,
        CancellationToken cancellationToken = default)
    {
        if (routeId == Guid.Empty) throw new ArgumentException("A dangerous route id is required.", nameof(routeId));
        if (userId == Guid.Empty) throw new ArgumentException("A user id is required.", nameof(userId));
        if (NormalizeVisibility(request.Visibility) != "private")
            throw new ArgumentException("A public dangerous route change requires map moderator approval.", nameof(request));
        ValidateDangerousRoute(request.RouteName, request.StartLatitude, request.StartLongitude,
            request.EndLatitude, request.EndLongitude, request.RiskLevel);
        var path = NormalizeDangerousRoutePath(request.PathCoordinates, request.StartLatitude,
            request.StartLongitude, request.EndLatitude, request.EndLongitude);

          var route = (await DangerousRouteRepository.GetOwnedByUserAsync(userId, cancellationToken))
            .FirstOrDefault(item => item.RouteId == routeId)
            ?? throw new KeyNotFoundException();
          if (!string.Equals(route.Visibility, "private", StringComparison.OrdinalIgnoreCase))
              throw new ArgumentException("A published dangerous route change requires map moderator approval.", nameof(request));
        if (await DangerousRouteRepository.GetPendingChangeRequestAsync(routeId, cancellationToken) is not null)
            throw new InvalidOperationException("This dangerous route already has a pending change request.");

        var now = _timeProvider.GetUtcNow().UtcDateTime;
        var result = await DangerousRouteRepository.UpdateAsync(
            new UpdateDangerousRouteData(
                routeId, request.RouteName.Trim(), NormalizeDescription(request.Description),
                request.StartLatitude, request.StartLongitude, request.EndLatitude, request.EndLongitude,
                path, NormalizeRisk(request.RiskLevel), "approved", null, null, null,
                now, NormalizeExpiresAt(request.ExpiresAt, now), "private"),
            cancellationToken) ?? throw new KeyNotFoundException();
        var response = ToResponse(result.Route, userId);
        await PublishDangerousRouteChangedAsync(response, result.WasPublic, userId, cancellationToken);
        return response;
    }

    public async Task<bool> DeleteDangerousRouteAsync(
        Guid routeId,
        CancellationToken cancellationToken = default)
    {
        var result = await DangerousRouteRepository.DeleteAsync(routeId, cancellationToken);
        if (result is null) return false;
        if (result.ImageOwnerId is { } ownerId && result.ImageFileName is { } fileName)
            await FileStorage.DeleteAsync(ownerId, fileName, cancellationToken);
        if (_dangerousRouteRealtimePublisher is not null)
            await _dangerousRouteRealtimePublisher.PublishDeletedAsync(routeId, result.WasPublic, cancellationToken);
        return true;
    }

    public async Task<bool> DeleteOwnedPrivateDangerousRouteAsync(
        Guid routeId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        if (routeId == Guid.Empty) throw new ArgumentException("A dangerous route id is required.", nameof(routeId));
        if (userId == Guid.Empty) throw new ArgumentException("A user id is required.", nameof(userId));
        var route = (await DangerousRouteRepository.GetOwnedByUserAsync(userId, cancellationToken))
            .FirstOrDefault(item => item.RouteId == routeId)
            ?? throw new KeyNotFoundException();
        return string.Equals(route.Visibility, "private", StringComparison.OrdinalIgnoreCase)
            && await DeleteDangerousRouteAsync(routeId, cancellationToken);
    }

    public async Task<CheckpointImageResponse?> GetDangerousRouteImageAsync(
        Guid routeId,
        bool includeUnapproved = false,
        Guid? requestingUserId = null,
        CancellationToken cancellationToken = default)
    {
        var route = await DangerousRouteRepository.GetDetailAsync(routeId, includeUnapproved, cancellationToken);
        if (route is not null
            && string.Equals(route.Visibility, "private", StringComparison.OrdinalIgnoreCase)
            && route.CreatedByAppUserId != requestingUserId)
            route = null;
        if (route is null && requestingUserId is not null)
        {
            var owned = await DangerousRouteRepository.GetDetailAsync(routeId, true, cancellationToken);
            if (owned?.CreatedByAppUserId == requestingUserId) route = owned;
        }
        if (route?.ImageOwnerId is not { } ownerId || route.ImageFileName is not { } fileName)
            return null;
        var content = await FileStorage.DownloadAsync(ownerId, fileName, cancellationToken);
        return content is null ? null : new CheckpointImageResponse(content.Bytes, content.ContentType);
    }

    public async Task<DangerousRouteChangeRequestResponse> CreateDangerousRouteChangeRequestAsync(
        Guid routeId,
        Guid userId,
        CreateDangerousRouteChangeRequest request,
        CancellationToken cancellationToken = default)
    {
        if (routeId == Guid.Empty) throw new ArgumentException("A dangerous route id is required.", nameof(routeId));
        if (userId == Guid.Empty) throw new ArgumentException("A user id is required.", nameof(userId));
        var route = await DangerousRouteRepository.GetDetailAsync(routeId, true, cancellationToken)
            ?? throw new KeyNotFoundException();
        if (route.CreatedByAppUserId != userId)
            throw new UnauthorizedAccessException("Only the dangerous route creator can request this change.");
        if (!string.Equals(route.Status, "approved", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Only approved dangerous routes can be changed or deleted.");
        if (await DangerousRouteRepository.GetPendingChangeRequestAsync(routeId, cancellationToken) is not null)
            throw new InvalidOperationException("This dangerous route already has a pending change request.");

        var requestType = request.RequestType.Trim().ToLowerInvariant();
        if (requestType is not ("update" or "delete"))
            throw new ArgumentException("Dangerous route change type must be update or delete.", nameof(request));

        if (requestType == "update")
        {
            if (request.RouteName is null || request.StartLatitude is null || request.StartLongitude is null
                || request.EndLatitude is null || request.EndLongitude is null || request.RiskLevel is null)
                throw new ArgumentException("Updated dangerous route details are required.", nameof(request));
            ValidateDangerousRoute(request.RouteName, request.StartLatitude.Value, request.StartLongitude.Value,
                request.EndLatitude.Value, request.EndLongitude.Value, request.RiskLevel);
        }

        var proposedPath = requestType == "update"
            ? NormalizeDangerousRoutePath(
                request.PathCoordinates ?? route.PathCoordinates
                    .Select(point => new DangerousRoutePoint(point.Latitude, point.Longitude))
                    .ToArray(),
                request.StartLatitude!.Value,
                request.StartLongitude!.Value,
                request.EndLatitude!.Value,
                request.EndLongitude!.Value)
            : null;

        var now = _timeProvider.GetUtcNow().UtcDateTime;
        var proposedVisibility = requestType == "update"
            ? NormalizeVisibility(request.Visibility ?? route.Visibility)
            : null;
        var proposedExpiresAt = requestType == "update"
            ? NormalizeExpiresAt(request.ExpiresAt, now)
            : null;
        var created = await DangerousRouteRepository.CreateChangeRequestAsync(
            new CreateDangerousRouteChangeRequestData(
                Guid.CreateVersion7(), routeId, userId, requestType,
                requestType == "update" ? request.RouteName!.Trim() : null,
                requestType == "update" ? NormalizeDescription(request.Description) : null,
                requestType == "update" ? request.StartLatitude : null,
                requestType == "update" ? request.StartLongitude : null,
                requestType == "update" ? request.EndLatitude : null,
                requestType == "update" ? request.EndLongitude : null,
                proposedPath,
                requestType == "update" ? NormalizeRisk(request.RiskLevel!) : null,
                now,
                proposedExpiresAt,
                proposedVisibility),
            cancellationToken);
        var response = ToChangeRequestResponse(created, userId);
        await PublishDangerousRouteChangedAsync(
            response.Route,
            IsPublicMapItem(route.Status, route.Visibility, route.ExpiresAt, now),
            userId,
            cancellationToken);
        await NotifyMapModerationRequestAsync(
            userId,
            NotificationConstants.DangerousRouteTarget,
            route.RouteId,
            route.RouteName,
            requestType,
            cancellationToken);
        return response;
    }

    public async Task<IReadOnlyList<DangerousRouteChangeRequestResponse>> GetPendingDangerousRouteChangeRequestsAsync(
        CancellationToken cancellationToken = default)
    {
        var requests = await DangerousRouteRepository.GetPendingChangeRequestsAsync(cancellationToken);
        return requests
            .Where(IsModeratorVisible)
            .Select(item => ToChangeRequestResponse(item))
            .ToArray();
    }

    public async Task<IReadOnlyList<DangerousRouteModerationRequestResponse>> GetPendingDangerousRouteModerationRequestsAsync(
        CancellationToken cancellationToken = default)
    {
        var routes = await DangerousRouteRepository.GetVisibleAsync(true, cancellationToken);
        var creations = routes
            .Where(route => route.Status == "pending"
                && route.CreatedByAppUserId is not null
                && string.Equals(route.Visibility, "public", StringComparison.OrdinalIgnoreCase))
            .Select(route => new DangerousRouteModerationRequestResponse(
                route.RouteId,
                "create",
                "pending",
                route.CreatedBy,
                route.RouteName,
                route.Description,
                route.StartLatitude,
                route.StartLongitude,
                route.EndLatitude,
                route.EndLongitude,
                route.RiskLevel,
                route.CreatedAt,
                ToResponse(route)));
        var changes = (await DangerousRouteRepository.GetPendingChangeRequestsAsync(cancellationToken))
            .Where(IsModeratorVisible);
        return creations
            .Concat(changes.Select(request => new DangerousRouteModerationRequestResponse(
                request.ChangeRequestId,
                request.RequestType,
                request.Status,
                request.RequestedBy,
                request.ProposedRouteName,
                request.ProposedDescription,
                request.ProposedStartLatitude,
                request.ProposedStartLongitude,
                request.ProposedEndLatitude,
                request.ProposedEndLongitude,
                request.ProposedRiskLevel,
                request.CreatedAt,
                ToResponse(request.Route))))
            .OrderBy(item => item.CreatedAt)
            .ToArray();
    }

    public async Task<DangerousRouteChangeRequestResponse> ReviewDangerousRouteChangeRequestAsync(
        Guid changeRequestId,
        Guid reviewerStaffId,
        ReviewDangerousRouteChangeRequest request,
        CancellationToken cancellationToken = default)
    {
        if (changeRequestId == Guid.Empty)
            throw new ArgumentException("A dangerous route change request id is required.", nameof(changeRequestId));
        if (reviewerStaffId == Guid.Empty)
            throw new ArgumentException("A staff id is required.", nameof(reviewerStaffId));
        var note = NormalizeReviewNote(request.ReviewNote);
        var result = await DangerousRouteRepository.ReviewChangeRequestAsync(
            changeRequestId,
            reviewerStaffId,
            request.Approved,
            note,
            _timeProvider.GetUtcNow().UtcDateTime,
            cancellationToken) ?? throw new KeyNotFoundException();
        var response = ToChangeRequestResponse(result.Request);
        await PublishDangerousRouteChangedAsync(
            ToResponse(result.Route),
            result.WasPublic,
            result.Route.CreatedByAppUserId,
            cancellationToken);
        await NotifyMapModerationResultAsync(
            reviewerStaffId,
            result.Request.RequestedByAppUserId,
            NotificationConstants.DangerousRouteTarget,
            result.Route.RouteId,
            result.Route.RouteName,
            request.Approved,
            cancellationToken,
            note,
            result.Request.RequestType);
        return response;
    }

    public async Task<SafetyVerificationResponse> SubmitSafetyVerificationAsync(
        Guid userId,
        SubmitSafetyVerificationRequest request,
        CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty) throw new ArgumentException("A user id is required.", nameof(userId));
        if (request.ClientResponseId == Guid.Empty)
            throw new ArgumentException("A client response id is required.", nameof(request));
        if (request.TargetId == Guid.Empty)
            throw new ArgumentException("A verification target id is required.", nameof(request));
        ValidateCoordinate(request.Latitude, request.Longitude, "verification location");
        var targetType = request.TargetType.Trim().ToLowerInvariant();
        if (targetType is not ("checkpoint" or "dangerous_route" or "danger_zone"))
            throw new ArgumentException("Verification target type is invalid.", nameof(request));
        var answer = request.Response.Trim().ToLowerInvariant();
        if (answer is not ("dangerous" or "safe" or "unknown"))
            throw new ArgumentException("Verification response is invalid.", nameof(request));

        var now = _timeProvider.GetUtcNow().UtcDateTime;
        var verificationRepository = SafetyVerificationRepository;
        var existing = await verificationRepository.GetByIdAsync(
            request.ClientResponseId,
            cancellationToken);
        if (existing is not null)
        {
            if (existing.UserId != userId || existing.TargetType != targetType
                || existing.TargetId != request.TargetId)
                throw new InvalidOperationException("The client response id is already in use.");
            var existingSummary = await verificationRepository.GetSummaryAsync(
                targetType, request.TargetId, cancellationToken);
            return BuildSafetyVerificationResponse(existing, existingSummary, false);
        }

        if (targetType == "checkpoint")
        {
            var checkpoint = await Repository.GetDetailAsync(request.TargetId, false, cancellationToken)
                ?? throw new KeyNotFoundException();
            EnsureSafetyVerificationIsOpen(
                checkpoint.Status,
                checkpoint.Visibility,
                checkpoint.CreatedAt,
                checkpoint.UpdatedAt,
                checkpoint.ExpiresAt,
                now);
            if (DistanceMeters(
                    request.Latitude,
                    request.Longitude,
                    checkpoint.Latitude,
                    checkpoint.Longitude) > MaximumSafetyVerificationDistanceMeters)
                throw new ArgumentException("Move closer to the checkpoint before verifying it.", nameof(request));
        }
        else if (targetType == "dangerous_route")
        {
            var route = await DangerousRouteRepository.GetDetailAsync(
                request.TargetId, false, cancellationToken) ?? throw new KeyNotFoundException();
            EnsureSafetyVerificationIsOpen(
                route.Status,
                route.Visibility,
                route.CreatedAt,
                route.UpdatedAt,
                route.ExpiresAt,
                now);
            if (DistanceToRouteMeters(request.Latitude, request.Longitude, route.PathCoordinates)
                > MaximumSafetyVerificationDistanceMeters)
                throw new ArgumentException("Move closer to the dangerous route before verifying it.", nameof(request));
        }
        else
        {
            var zone = await DangerZoneRepository.GetDetailAsync(
                request.TargetId, false, cancellationToken) ?? throw new KeyNotFoundException();
            EnsureSafetyVerificationIsOpen(
                zone.Status,
                "public",
                zone.CreatedAt,
                zone.UpdatedAt,
                zone.ExpiresAt,
                now);
            if (DistanceToDangerZoneMeters(request.Latitude, request.Longitude, zone.Boundary)
                > MaximumSafetyVerificationDistanceMeters)
                throw new ArgumentException("Move closer to the danger zone before verifying it.", nameof(request));
        }

        if (await verificationRepository.HasResponseAsync(
                userId, targetType, request.TargetId, cancellationToken))
            throw new InvalidOperationException("You have already verified this location.");

        var verification = await verificationRepository.CreateAsync(
            new CreateSafetyVerificationData(
                request.ClientResponseId,
                userId,
                targetType,
                request.TargetId,
                answer,
                request.Latitude,
                request.Longitude,
                now),
            cancellationToken);
        var summary = await verificationRepository.GetSummaryAsync(
            targetType, request.TargetId, cancellationToken);
        var decisiveCount = summary.DangerousCount + summary.SafeCount;
        var firstTwoResponsesAreSafe = summary.SafeCount == 2
            && summary.DangerousCount == 0
            && summary.UnknownCount == 0;
        var shouldArchive = firstTwoResponsesAreSafe
            || decisiveCount >= MinimumDecisiveSafetyResponses
                && (double)summary.SafeCount / decisiveCount >= SafeArchiveRatio;
        var archived = shouldArchive && await verificationRepository.ArchiveTargetAsync(
            targetType, request.TargetId, now, cancellationToken);
        var shouldExtend = !archived
            && decisiveCount >= MinimumDangerousExtensionResponses
            && (double)summary.DangerousCount / decisiveCount >= DangerousExtensionRatio;
        var extendedUntil = shouldExtend
            ? now.Add(targetType switch
            {
                "checkpoint" => CheckpointDangerExtension,
                "dangerous_route" => DangerousRouteExtension,
                _ => DangerZoneExtension
            })
            : (DateTime?)null;
        var extended = extendedUntil is not null
            && await verificationRepository.ExtendTargetExpirationAsync(
                targetType, request.TargetId, extendedUntil.Value, now, cancellationToken);
        if ((archived || extended) && targetType == "checkpoint")
        {
            var checkpoint = await Repository.GetDetailAsync(request.TargetId, true, cancellationToken);
            if (checkpoint is not null)
                await PublishChangedAsync(
                    ToResponse(checkpoint),
                    true,
                    checkpoint.CreatedByAppUserId,
                    cancellationToken);
        }
        else if ((archived || extended) && targetType == "dangerous_route")
        {
            var route = await DangerousRouteRepository.GetDetailAsync(request.TargetId, true, cancellationToken);
            if (route is not null)
                await PublishDangerousRouteChangedAsync(
                    ToResponse(route),
                    true,
                    route.CreatedByAppUserId,
                    cancellationToken);
        }
        else if (archived || extended)
        {
            var zone = await DangerZoneRepository.GetDetailAsync(request.TargetId, true, cancellationToken);
            if (zone is not null)
                await PublishDangerZoneChangedAsync(
                    ToResponse(zone),
                    true,
                    cancellationToken);
        }
        return BuildSafetyVerificationResponse(
            verification, summary, archived, extended, extended ? extendedUntil : null);
    }

    public async Task<IReadOnlyList<SafetyVerificationTargetResponse>> GetSubmittedSafetyVerificationsAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty) throw new ArgumentException("A user id is required.", nameof(userId));
        var verifications = await SafetyVerificationRepository.GetByUserAsync(userId, cancellationToken);
        return verifications
            .Select(item => new SafetyVerificationTargetResponse(item.TargetType, item.TargetId))
            .Distinct()
            .ToArray();
    }

    private async Task EnsureSubmissionAllowedAsync(
        Guid userId,
        string submissionType,
        string visibility,
        DateTime now,
        CancellationToken cancellationToken)
    {
        var submissions = new List<(
            DateTime CreatedAt,
            string Status,
            string Visibility,
            string Type)>();
        if (_checkpointRepository is not null)
        {
            var checkpoints = await _checkpointRepository.GetOwnedByUserAsync(
                userId,
                cancellationToken);
            submissions.AddRange(checkpoints
                .Select(item => (
                    item.CreatedAt,
                    item.Status,
                    item.Visibility,
                    Type: "checkpoint")));
        }

        if (_dangerousRouteRepository is not null)
        {
            var routes = await _dangerousRouteRepository.GetOwnedByUserAsync(
                userId,
                cancellationToken);
            submissions.AddRange(routes
                .Select(item => (
                    item.CreatedAt,
                    item.Status,
                    item.Visibility,
                    Type: "dangerous_route")));
        }

        if (string.Equals(visibility, "public", StringComparison.OrdinalIgnoreCase))
        {
            var pendingCount = submissions.Count(item =>
                string.Equals(item.Visibility, "public", StringComparison.OrdinalIgnoreCase)
                && string.Equals(item.Status, "pending", StringComparison.OrdinalIgnoreCase));
            if (pendingCount >= _submissionLimits.MaxPendingPublicSubmissions)
                throw new MapSubmissionLimitException(
                    $"You already have {pendingCount} public map warnings waiting for review. "
                    + "Wait for a map moderator to review one before submitting another.");
        }

        var window = TimeSpan.FromHours(_submissionLimits.WindowHours);
        var windowStart = now - window;
        var recentSubmissions = submissions
            .Where(item => item.CreatedAt > windowStart
                && string.Equals(item.Type, submissionType, StringComparison.Ordinal))
            .OrderBy(item => item.CreatedAt)
            .ToArray();
        if (recentSubmissions.Length >= _submissionLimits.MaxSubmissionsPerTypePerWindow)
        {
            var retryAt = recentSubmissions[0].CreatedAt + window;
            throw new MapSubmissionLimitException(
                $"You can submit at most {_submissionLimits.MaxSubmissionsPerTypePerWindow} "
                + $"{submissionType.Replace('_', ' ')} items every {_submissionLimits.WindowHours} hours.",
                GetRetryAfterSeconds(retryAt, now));
        }

        if (submissions.Count > 0)
        {
            var latestSubmission = submissions.MaxBy(item => item.CreatedAt);
            var retryAt = latestSubmission.CreatedAt
                .AddMinutes(_submissionLimits.CooldownMinutes);
            if (retryAt > now)
                throw new MapSubmissionLimitException(
                    $"Please wait {_submissionLimits.CooldownMinutes} minutes between map submissions.",
                    GetRetryAfterSeconds(retryAt, now));
        }
    }

    private static int GetRetryAfterSeconds(DateTime retryAt, DateTime now) =>
        Math.Max(1, (int)Math.Ceiling((retryAt - now).TotalSeconds));

    private ICheckpointRepository Repository => _checkpointRepository
        ?? throw new InvalidOperationException("Checkpoint persistence is not configured.");

    private IMapDirectionsClient MapDirectionsClient => _mapDirectionsClient
        ?? throw new ExternalServiceUnavailableException("Map directions is not configured.");

    private IDangerousRouteRepository DangerousRouteRepository => _dangerousRouteRepository
        ?? throw new InvalidOperationException("Dangerous route persistence is not configured.");

    private IDangerZoneRepository DangerZoneRepository => _dangerZoneRepository
        ?? throw new InvalidOperationException("Danger zone persistence is not configured.");

    private IDangerZoneImageStorage DangerZoneImageStorage => _dangerZoneImageStorage
        ?? throw new InvalidOperationException("Danger zone image storage is not configured.");

    private Task UploadDangerZoneImageAsync(
        Guid zoneId,
        Stream? image,
        string? imageFileName,
        string? imageContentType,
        long imageSizeBytes,
        CancellationToken cancellationToken)
    {
        if (image is null) return Task.CompletedTask;
        if (string.IsNullOrWhiteSpace(imageFileName))
            throw new ArgumentException("The danger zone image file name is required.", nameof(imageFileName));
        return DangerZoneImageStorage.UploadAsync(
            zoneId,
            image,
            imageFileName,
            imageContentType,
            imageSizeBytes,
            cancellationToken);
    }

    private static void ValidateRequiredDangerZoneImage(
        Stream? image,
        string? imageFileName,
        string? imageContentType,
        long imageSizeBytes)
    {
        if (image is null || imageSizeBytes is <= 0 or > MaximumImageSizeBytes)
            throw new ArgumentException(
                "A danger zone image up to 10 MB is required.",
                nameof(image));
        if (string.IsNullOrWhiteSpace(imageFileName))
            throw new ArgumentException(
                "The danger zone image file name is required.",
                nameof(imageFileName));
        if (string.IsNullOrWhiteSpace(imageContentType)
            || !imageContentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException(
                "The danger zone attachment must be an image.",
                nameof(image));
    }

    private IMapSafetyVerificationRepository SafetyVerificationRepository => _safetyVerificationRepository
        ?? throw new InvalidOperationException("Map safety verification persistence is not configured.");

    private IEvidenceFileStorage FileStorage => _fileStorage
        ?? throw new InvalidOperationException("Checkpoint image storage is not configured.");

    private async Task<EvidenceStoredFile?> UploadOptionalCheckpointImageAsync(
        Guid ownerId,
        Stream? image,
        string? imageFileName,
        string? imageContentType,
        long imageSizeBytes,
        CancellationToken cancellationToken)
    {
        if (image is null) return null;
        if (imageSizeBytes is <= 0 or > MaximumImageSizeBytes)
            throw new ArgumentException("The checkpoint photo must be no larger than 10 MB.", nameof(image));
        if (string.IsNullOrWhiteSpace(imageFileName))
            throw new ArgumentException("The checkpoint photo file name is required.", nameof(imageFileName));

        var stored = await FileStorage.UploadAsync(
            ownerId,
            image,
            imageFileName,
            imageContentType,
            imageSizeBytes,
            cancellationToken);
        if (string.Equals(stored.MediaType, "image", StringComparison.Ordinal)) return stored;

        await FileStorage.DeleteAsync(ownerId, stored.FileName, cancellationToken);
        throw new ArgumentException("The checkpoint attachment must be an image.", nameof(image));
    }

    private async Task<EvidenceStoredFile> UploadRequiredDangerousRouteImageAsync(
        Guid ownerId,
        Stream image,
        string imageFileName,
        string? imageContentType,
        long imageSizeBytes,
        CancellationToken cancellationToken)
    {
        if (imageSizeBytes is <= 0 or > MaximumImageSizeBytes)
            throw new ArgumentException("A dangerous route photo up to 10 MB is required.", nameof(image));
        if (string.IsNullOrWhiteSpace(imageFileName))
            throw new ArgumentException("The dangerous route photo file name is required.", nameof(imageFileName));
        var stored = await FileStorage.UploadAsync(
            ownerId, image, imageFileName, imageContentType, imageSizeBytes, cancellationToken);
        if (string.Equals(stored.MediaType, "image", StringComparison.Ordinal)) return stored;
        await FileStorage.DeleteAsync(ownerId, stored.FileName, cancellationToken);
        throw new ArgumentException("The dangerous route attachment must be an image.", nameof(image));
    }

    private async Task<EvidenceStoredFile?> UploadOptionalDangerousRouteImageAsync(
        Guid ownerId,
        Stream? image,
        string? imageFileName,
        string? imageContentType,
        long imageSizeBytes,
        CancellationToken cancellationToken)
    {
        if (image is null) return null;
        if (imageSizeBytes is <= 0 or > MaximumImageSizeBytes)
            throw new ArgumentException("The dangerous route photo must be no larger than 10 MB.", nameof(image));
        if (string.IsNullOrWhiteSpace(imageFileName))
            throw new ArgumentException("The dangerous route photo file name is required.", nameof(imageFileName));
        var stored = await FileStorage.UploadAsync(
            ownerId, image, imageFileName, imageContentType, imageSizeBytes, cancellationToken);
        if (string.Equals(stored.MediaType, "image", StringComparison.Ordinal)) return stored;
        await FileStorage.DeleteAsync(ownerId, stored.FileName, cancellationToken);
        throw new ArgumentException("The dangerous route attachment must be an image.", nameof(image));
    }

    private Task PublishDangerousRouteChangedAsync(
        DangerousRouteResponse route,
        bool wasPublic,
        Guid? ownerUserId,
        CancellationToken cancellationToken) =>
        _dangerousRouteRealtimePublisher?.PublishChangedAsync(
            route,
            wasPublic,
            ownerUserId,
            cancellationToken)
        ?? Task.CompletedTask;

    private static CheckpointResponse ToResponse(CheckpointData checkpoint, Guid? currentUserId = null) => new(
        checkpoint.CheckpointId,
        checkpoint.CheckpointName,
        checkpoint.Description,
        checkpoint.Latitude,
        checkpoint.Longitude,
        checkpoint.RiskLevel,
        checkpoint.Status,
        checkpoint.ImageFileName is null ? null : $"/map/checkpoints/{checkpoint.CheckpointId}/image",
        checkpoint.CreatedBy,
        currentUserId is not null && checkpoint.CreatedByAppUserId == currentUserId,
        checkpoint.PendingChangeType,
        checkpoint.PendingChangeStatus,
        checkpoint.CreatedAt,
        checkpoint.UpdatedAt,
        checkpoint.Visibility,
        checkpoint.ExpiresAt,
        GetSafetyVerificationEligibleAt(
            checkpoint.Status,
            checkpoint.Visibility,
            checkpoint.CreatedAt,
            checkpoint.UpdatedAt,
            checkpoint.ExpiresAt))
    {
        CreatorAvatarUrl = checkpoint.CreatorAvatarUrl,
        CreatorRole = checkpoint.CreatorRole
    };

    private static CheckpointChangeRequestResponse ToChangeRequestResponse(
        CheckpointChangeRequestData request,
        Guid? currentUserId = null) => new(
            request.ChangeRequestId,
            request.RequestType,
            request.Status,
            request.RequestedBy,
            request.ProposedCheckpointName,
            request.ProposedDescription,
            request.ProposedLatitude,
            request.ProposedLongitude,
            request.ProposedRiskLevel,
            request.ProposedImageFileName is null
                ? null
                : $"/map/checkpoint-change-requests/{request.ChangeRequestId}/image",
            request.ReviewNote,
            request.CreatedAt,
            request.UpdatedAt,
            request.ReviewedAt,
            request.ProposedVisibility,
            request.ProposedExpiresAt,
            ToResponse(request.Checkpoint, currentUserId));

    private static DangerousRouteResponse ToResponse(DangerousRouteData route, Guid? currentUserId = null) => new(
        route.RouteId,
        route.RouteName,
        route.Description,
        route.StartLatitude,
        route.StartLongitude,
        route.EndLatitude,
        route.EndLongitude,
        route.PathCoordinates.Select(point => new DangerousRoutePoint(point.Latitude, point.Longitude)).ToArray(),
        route.RiskLevel,
        route.Status,
        route.ImageFileName is null ? null : $"/map/dangerous-routes/{route.RouteId}/image",
        route.CreatedBy,
        currentUserId is not null && route.CreatedByAppUserId == currentUserId,
        route.PendingChangeType,
        route.PendingChangeStatus,
        route.CreatedAt,
        route.UpdatedAt,
        route.ExpiresAt,
        route.Visibility,
        GetSafetyVerificationEligibleAt(
            route.Status,
            route.Visibility,
            route.CreatedAt,
            route.UpdatedAt,
            route.ExpiresAt))
    {
        CreatorAvatarUrl = route.CreatorAvatarUrl,
        CreatorRole = route.CreatorRole
    };

    private static DangerZoneResponse ToResponse(DangerZoneData zone) => new(
        zone.ZoneId,
        zone.ZoneName,
        zone.Description,
        zone.Boundary.Select(point => new DangerZonePoint(point.Latitude, point.Longitude)).ToArray(),
        zone.RiskLevel,
        zone.Status,
        $"/map/danger-zones/{zone.ZoneId}/image",
        zone.CreatedBy,
        zone.CreatedAt,
        zone.UpdatedAt,
        zone.ExpiresAt,
        GetSafetyVerificationEligibleAt(
            zone.Status,
            "public",
            zone.CreatedAt,
            zone.UpdatedAt,
            zone.ExpiresAt))
    {
        CreatorAvatarUrl = zone.CreatorAvatarUrl,
        CreatorRole = zone.CreatorRole
    };

    private static DangerousRouteChangeRequestResponse ToChangeRequestResponse(
        DangerousRouteChangeRequestData request,
        Guid? currentUserId = null) => new(
            request.ChangeRequestId,
            request.RouteId,
            request.RequestedByAppUserId,
            request.RequestedBy,
            request.RequestType,
            request.Status,
            request.ProposedRouteName,
            request.ProposedDescription,
            request.ProposedStartLatitude,
            request.ProposedStartLongitude,
            request.ProposedEndLatitude,
            request.ProposedEndLongitude,
            request.ProposedRiskLevel,
            request.ReviewNote,
            request.CreatedAt,
            request.ReviewedAt,
            request.ProposedExpiresAt,
            request.ProposedVisibility,
            ToResponse(request.Route, currentUserId));

    private static void ValidateCommon(string name, double latitude, double longitude, string riskLevel)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > 150)
            throw new ArgumentException("Checkpoint name must contain 1 to 150 characters.", nameof(name));
        ValidateCoordinate(latitude, longitude, "checkpoint location");
        if (!RiskLevels.Contains(riskLevel.Trim()))
            throw new ArgumentException("Risk level is invalid.", nameof(riskLevel));
    }

    private static void ValidateDangerousRoute(
        string name,
        double startLatitude,
        double startLongitude,
        double endLatitude,
        double endLongitude,
        string riskLevel)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > 150)
            throw new ArgumentException("Dangerous route name must contain 1 to 150 characters.", nameof(name));
        ValidateCoordinate(startLatitude, startLongitude, "dangerous route start");
        ValidateCoordinate(endLatitude, endLongitude, "dangerous route end");
        if (startLatitude == endLatitude && startLongitude == endLongitude)
            throw new ArgumentException("Dangerous route start and end points must be different.");
        if (string.IsNullOrWhiteSpace(riskLevel) || !RiskLevels.Contains(riskLevel.Trim()))
            throw new ArgumentException("Risk level is invalid.", nameof(riskLevel));
    }

    private static void ValidateDangerZone(
        string name,
        string? description,
        string riskLevel)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > 150)
            throw new ArgumentException("Danger zone name must contain 1 to 150 characters.", nameof(name));
        _ = NormalizeDescription(description);
        if (string.IsNullOrWhiteSpace(riskLevel) || !RiskLevels.Contains(riskLevel.Trim()))
            throw new ArgumentException("Risk level is invalid.", nameof(riskLevel));
    }

    private static IReadOnlyList<DangerZonePointData> NormalizeDangerZoneBoundary(
        IReadOnlyList<DangerZonePoint>? boundary)
    {
        if (boundary is null || boundary.Count < 3)
            throw new ArgumentException("A danger zone boundary requires at least three points.", nameof(boundary));
        if (boundary.Count > 10_000)
            throw new ArgumentException("Danger zone boundary contains too many points.", nameof(boundary));

        var points = boundary
            .Select(point =>
            {
                ValidateCoordinate(point.Latitude, point.Longitude, "danger zone boundary");
                return new DangerZonePointData(point.Latitude, point.Longitude);
            })
            .ToList();
        if (points[0] != points[^1]) points.Add(points[0]);
        if (points.Take(points.Count - 1).Distinct().Count() < 3)
            throw new ArgumentException("A danger zone boundary requires three distinct points.", nameof(boundary));

        var signedArea = 0d;
        for (var index = 0; index < points.Count - 1; index++)
            signedArea += points[index].Longitude * points[index + 1].Latitude
                - points[index + 1].Longitude * points[index].Latitude;
        if (Math.Abs(signedArea) < 1e-12)
            throw new ArgumentException("Danger zone boundary must enclose an area.", nameof(boundary));
        return points;
    }

    private static IReadOnlyList<DangerousRoutePointData> NormalizeDangerousRoutePath(
        IReadOnlyList<DangerousRoutePoint>? path,
        double startLatitude,
        double startLongitude,
        double endLatitude,
        double endLongitude)
    {
        IReadOnlyList<DangerousRoutePoint> points = path is { Count: >= 2 }
            ? path
            : [
                new DangerousRoutePoint(startLatitude, startLongitude),
                new DangerousRoutePoint(endLatitude, endLongitude)
            ];
        if (points.Count > 10_000)
            throw new ArgumentException("Dangerous route path contains too many points.", nameof(path));
        foreach (var point in points)
            ValidateCoordinate(point.Latitude, point.Longitude, "dangerous route path");
        return points.Select(point => new DangerousRoutePointData(point.Latitude, point.Longitude)).ToArray();
    }

    private static void ValidateCoordinate(double latitude, double longitude, string label)
    {
        if (!double.IsFinite(latitude) || latitude is < -90 or > 90
            || !double.IsFinite(longitude) || longitude is < -180 or > 180)
            throw new ArgumentException($"The {label} coordinates are invalid.");
    }

    private static string NormalizeRisk(string value) => value.Trim().ToLowerInvariant();

    private static string NormalizeVisibility(string? value)
    {
        var visibility = value?.Trim().ToLowerInvariant();
        return visibility is "public" or "private"
            ? visibility
            : throw new ArgumentException("Visibility must be public or private.", nameof(value));
    }

    private static DateTime? NormalizeExpiresAt(DateTime? value, DateTime now)
    {
        if (value is null) return null;
        var expiresAt = value.Value.Kind == DateTimeKind.Utc
            ? value.Value
            : value.Value.ToUniversalTime();
        if (expiresAt <= now)
            throw new ArgumentException("Expiration time must be in the future.", nameof(value));
        return expiresAt;
    }

    private static bool IsPublicMapItem(
        string status,
        string visibility,
        DateTime? expiresAt,
        DateTime now) =>
        string.Equals(status, "approved", StringComparison.OrdinalIgnoreCase)
        && string.Equals(visibility, "public", StringComparison.OrdinalIgnoreCase)
        && (expiresAt is null || expiresAt > now);

    private static bool IsModeratorVisible(CheckpointChangeRequestData request) =>
        string.Equals(request.Checkpoint.Visibility, "public", StringComparison.OrdinalIgnoreCase)
        || string.Equals(request.ProposedVisibility, "public", StringComparison.OrdinalIgnoreCase);

    private static bool IsModeratorVisible(DangerousRouteChangeRequestData request) =>
        string.Equals(request.Route.Visibility, "public", StringComparison.OrdinalIgnoreCase)
        || string.Equals(request.ProposedVisibility, "public", StringComparison.OrdinalIgnoreCase);

    private Task PublishDangerZoneChangedAsync(
        DangerZoneResponse zone,
        bool wasPublic,
        CancellationToken cancellationToken) =>
        _dangerZoneRealtimePublisher?.PublishChangedAsync(
            zone,
            wasPublic,
            cancellationToken) ?? Task.CompletedTask;

    private static bool IsPublicDangerZone(string? status, DateTime? expiresAt) =>
        string.Equals(status, "approved", StringComparison.OrdinalIgnoreCase)
        && (expiresAt is null || expiresAt > DateTime.UtcNow);

    private Task PublishChangedAsync(
        CheckpointResponse checkpoint,
        bool wasPublic,
        Guid? ownerUserId,
        CancellationToken cancellationToken) =>
        _realtimePublisher?.PublishChangedAsync(
            checkpoint,
            wasPublic,
            ownerUserId,
            cancellationToken)
        ?? Task.CompletedTask;

    private static string NormalizeStatus(string value)
    {
        var status = value.Trim().ToLowerInvariant();
        return Statuses.Contains(status)
            ? status
            : throw new ArgumentException("Checkpoint status is invalid.", nameof(value));
    }

    private static string? NormalizeDescription(string? value)
    {
        var description = value?.Trim();
        if (description?.Length > 2000)
            throw new ArgumentException("Description cannot exceed 2000 characters.", nameof(value));
        return string.IsNullOrEmpty(description) ? null : description;
    }

    private static string? NormalizeReviewNote(string? value)
    {
        var note = value?.Trim();
        if (note?.Length > 1000)
            throw new ArgumentException("Review note cannot exceed 1000 characters.", nameof(value));
        return string.IsNullOrEmpty(note) ? null : note;
    }

    internal static double DistanceMeters(
        double firstLatitude,
        double firstLongitude,
        double secondLatitude,
        double secondLongitude)
    {
        const double earthRadiusMeters = 6_371_000;
        static double Radians(double degrees) => degrees * Math.PI / 180;
        var latitudeDelta = Radians(secondLatitude - firstLatitude);
        var longitudeDelta = Radians(secondLongitude - firstLongitude);
        var firstLatitudeRadians = Radians(firstLatitude);
        var secondLatitudeRadians = Radians(secondLatitude);
        var a = Math.Pow(Math.Sin(latitudeDelta / 2), 2)
            + Math.Cos(firstLatitudeRadians) * Math.Cos(secondLatitudeRadians)
            * Math.Pow(Math.Sin(longitudeDelta / 2), 2);
        return earthRadiusMeters * 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
    }

    private static SafetyVerificationResponse BuildSafetyVerificationResponse(
        SafetyVerificationData verification,
        SafetyVerificationSummaryData summary,
        bool archived,
        bool extended = false,
        DateTime? extendedUntil = null)
    {
        var decisiveCount = summary.DangerousCount + summary.SafeCount;
        var assessment = archived
            ? "safe"
            : extended
                ? "dangerous"
                : decisiveCount >= MinimumDecisiveSafetyResponses
                && (double)summary.DangerousCount / decisiveCount >= SafeArchiveRatio
                    ? "dangerous"
                    : "inconclusive";
        return new SafetyVerificationResponse(
            verification.VerificationId,
            verification.TargetType,
            verification.TargetId,
            verification.Response,
            summary.DangerousCount,
            summary.SafeCount,
            summary.UnknownCount,
            assessment,
            archived,
            verification.CreatedAt,
            extended,
            extendedUntil);
    }

    private static void EnsureSafetyVerificationIsOpen(
        string status,
        string visibility,
        DateTime createdAt,
        DateTime updatedAt,
        DateTime? expiresAt,
        DateTime now)
    {
        var eligibleAt = GetSafetyVerificationEligibleAt(
            status, visibility, createdAt, updatedAt, expiresAt);
        if (eligibleAt is null || now < eligibleAt || expiresAt <= now)
            throw new InvalidOperationException(
                "Safety verification opens after half of this warning's lifetime has elapsed.");
    }

    private static DateTime? GetSafetyVerificationEligibleAt(
        string status,
        string visibility,
        DateTime createdAt,
        DateTime updatedAt,
        DateTime? expiresAt)
    {
        if (!string.Equals(status, "approved", StringComparison.OrdinalIgnoreCase)
            || !string.Equals(visibility, "public", StringComparison.OrdinalIgnoreCase)
            || expiresAt is null)
            return null;

        var activeFrom = updatedAt > createdAt ? updatedAt : createdAt;
        var lifetime = expiresAt.Value - activeFrom;
        if (lifetime <= TimeSpan.Zero) return null;
        return activeFrom.AddTicks(lifetime.Ticks / 2);
    }

    private static bool ShouldNotifyModerationResult(
        string previousStatus,
        string currentStatus) =>
        string.Equals(previousStatus, "pending", StringComparison.OrdinalIgnoreCase)
        && (string.Equals(currentStatus, "approved", StringComparison.OrdinalIgnoreCase)
            || string.Equals(currentStatus, "rejected", StringComparison.OrdinalIgnoreCase));

    private async Task NotifyMapModerationResultAsync(
        Guid reviewerStaffId,
        Guid recipientUserId,
        string targetType,
        Guid targetId,
        string targetName,
        bool approved,
        CancellationToken cancellationToken,
        string? reviewNote = null,
        string? changeRequestType = null)
    {
        if (_mapModerationNotifier is null) return;
        try
        {
            await _mapModerationNotifier.NotifyMapModerationResultAsync(
                reviewerStaffId,
                recipientUserId,
                targetType,
                targetId,
                targetName,
                approved,
                reviewNote,
                changeRequestType,
                cancellationToken: cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            _logger?.LogError(
                exception,
                "Map moderation notification for {TargetType} {TargetId} could not be queued.",
                targetType,
                targetId);
        }
    }

    private async Task NotifyMapModerationRequestAsync(
        Guid requesterUserId,
        string targetType,
        Guid targetId,
        string targetName,
        string requestType,
        CancellationToken cancellationToken)
    {
        if (_mapModerationNotifier is null) return;
        try
        {
            await _mapModerationNotifier.NotifyMapModerationRequestAsync(
                requesterUserId,
                targetType,
                targetId,
                targetName,
                requestType,
                cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            _logger?.LogError(
                exception,
                "Map moderation request notification for {TargetType} {TargetId} could not be queued.",
                targetType,
                targetId);
        }
    }

    private static double DistanceToRouteMeters(
        double latitude,
        double longitude,
        IReadOnlyList<DangerousRoutePointData> path)
    {
        if (path.Count == 0) return double.PositiveInfinity;
        if (path.Count == 1)
            return DistanceMeters(latitude, longitude, path[0].Latitude, path[0].Longitude);
        var minimum = double.PositiveInfinity;
        for (var index = 0; index < path.Count - 1; index++)
        {
            var start = path[index];
            var end = path[index + 1];
            var longitudeScale = 111_320 * Math.Abs(Math.Cos(latitude * Math.PI / 180));
            const double latitudeScale = 110_540;
            var startX = (start.Longitude - longitude) * longitudeScale;
            var startY = (start.Latitude - latitude) * latitudeScale;
            var endX = (end.Longitude - longitude) * longitudeScale;
            var endY = (end.Latitude - latitude) * latitudeScale;
            var deltaX = endX - startX;
            var deltaY = endY - startY;
            var lengthSquared = deltaX * deltaX + deltaY * deltaY;
            var projection = lengthSquared == 0
                ? 0
                : Math.Clamp(-(startX * deltaX + startY * deltaY) / lengthSquared, 0, 1);
            var closestX = startX + projection * deltaX;
            var closestY = startY + projection * deltaY;
            minimum = Math.Min(minimum, Math.Sqrt(closestX * closestX + closestY * closestY));
        }
        return minimum;
    }

    private static double DistanceToDangerZoneMeters(
        double latitude,
        double longitude,
        IReadOnlyList<DangerZonePointData> boundary)
    {
        if (boundary.Count < 3) return double.PositiveInfinity;
        var inside = false;
        for (int current = 0, previous = boundary.Count - 1;
             current < boundary.Count;
             previous = current++)
        {
            var currentPoint = boundary[current];
            var previousPoint = boundary[previous];
            if ((currentPoint.Latitude > latitude) != (previousPoint.Latitude > latitude)
                && longitude < (previousPoint.Longitude - currentPoint.Longitude)
                    * (latitude - currentPoint.Latitude)
                    / (previousPoint.Latitude - currentPoint.Latitude)
                    + currentPoint.Longitude)
                inside = !inside;
        }
        if (inside) return 0;

        var closedBoundary = boundary[0] == boundary[^1]
            ? boundary
            : [.. boundary, boundary[0]];
        return DistanceToRouteMeters(
            latitude,
            longitude,
            closedBoundary
                .Select(point => new DangerousRoutePointData(point.Latitude, point.Longitude))
                .ToArray());
    }
}
