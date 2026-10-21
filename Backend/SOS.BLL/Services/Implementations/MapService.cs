using SOS.BLL.Services.Interfaces;
using SOS.BLL.Mappings;
using SOS.DAL.ExternalServices.Interfaces;
using SOS.BLL.DTOs.Map;
using SOS.DAL.ExternalServices.Models;
using SOS.DAL.Repositories.Interfaces;
using SOS.DAL.Repositories.Models;

namespace SOS.BLL.Services.Implementations;

public sealed class MapService : IMapService
{
    private readonly IMapProviderConfiguration _providerConfiguration;
    private readonly IMapPlacesClient _mapPlacesClient;
    private readonly ICheckpointRepository? _checkpointRepository;
    private readonly IEvidenceFileStorage? _fileStorage;
    private readonly TimeProvider _timeProvider;
    private readonly ICheckpointRealtimePublisher? _realtimePublisher;

    private static readonly HashSet<string> RiskLevels =
        new(StringComparer.OrdinalIgnoreCase) { "unknown", "low", "medium", "high", "critical" };
    private static readonly HashSet<string> Statuses =
        new(StringComparer.OrdinalIgnoreCase) { "pending", "approved", "rejected", "archived" };
    private const double MaximumCreationDistanceMeters = 200;
    private const long MaximumImageSizeBytes = 10 * 1024 * 1024;

    public MapService(
        IMapProviderConfiguration providerConfiguration,
        IMapPlacesClient mapPlacesClient,
        ICheckpointRepository? checkpointRepository = null,
        IEvidenceFileStorage? fileStorage = null,
        TimeProvider? timeProvider = null,
        ICheckpointRealtimePublisher? realtimePublisher = null)
    {
        _providerConfiguration = providerConfiguration;
        _mapPlacesClient = mapPlacesClient;
        _checkpointRepository = checkpointRepository;
        _fileStorage = fileStorage;
        _timeProvider = timeProvider ?? TimeProvider.System;
        _realtimePublisher = realtimePublisher;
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

        // The combined result includes temporary Mapbox data, so BLL must not cache it.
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

    public async Task<IReadOnlyList<CheckpointResponse>> GetCheckpointsAsync(
        bool includeUnapproved = false,
        CancellationToken cancellationToken = default)
    {
        var checkpoints = await Repository.GetVisibleAsync(includeUnapproved, cancellationToken);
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

        var now = _timeProvider.GetUtcNow().UtcDateTime;
        var checkpointData = new CreateCheckpointData(
            Guid.CreateVersion7(),
            request.ClientRequestId,
            request.CheckpointName.Trim(),
            NormalizeDescription(request.Description),
            request.Latitude,
            request.Longitude,
            NormalizeRisk(request.RiskLevel),
            "pending",
            stored.FileName,
            userId,
            userId,
            null,
            null,
            now,
            now);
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
        var response = ToResponse(checkpoint);
        await PublishChangedAsync(response, false, cancellationToken);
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
        ValidateCommon(request.CheckpointName, request.Latitude, request.Longitude, request.RiskLevel);
        var status = NormalizeStatus(request.Status);
        var storedImage = await UploadOptionalCheckpointImageAsync(
            staffId,
            image,
            imageFileName,
            imageContentType,
            imageSizeBytes,
            cancellationToken);
        var now = _timeProvider.GetUtcNow().UtcDateTime;
        var checkpointData = new CreateCheckpointData(
            Guid.CreateVersion7(),
            null,
            request.CheckpointName.Trim(),
            NormalizeDescription(request.Description),
            request.Latitude,
            request.Longitude,
            NormalizeRisk(request.RiskLevel),
            status,
            storedImage?.FileName,
            storedImage is null ? null : staffId,
            null,
            staffId,
            status == "pending" ? null : staffId,
            now,
            now);
        CheckpointData checkpoint;
        try
        {
            checkpoint = await Repository.CreateAsync(checkpointData, cancellationToken);
        }
        catch
        {
            if (storedImage is not null)
                await FileStorage.DeleteAsync(staffId, storedImage.FileName, CancellationToken.None);
            throw;
        }
        var response = ToResponse(checkpoint);
        await PublishChangedAsync(response, false, cancellationToken);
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
                    _timeProvider.GetUtcNow().UtcDateTime),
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
        await PublishChangedAsync(response, result.WasPublic, cancellationToken);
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
                cancellationToken);
        }
        return true;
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

        EvidenceStoredFile? storedImage = null;
        if (requestType == "update")
        {
            if (request.CheckpointName is null || request.Latitude is null
                || request.Longitude is null || request.RiskLevel is null)
                throw new ArgumentException("Updated checkpoint details are required.", nameof(request));
            ValidateCommon(request.CheckpointName, request.Latitude.Value, request.Longitude.Value, request.RiskLevel);
            storedImage = await UploadOptionalCheckpointImageAsync(
                userId,
                image,
                imageFileName,
                imageContentType,
                imageSizeBytes,
                cancellationToken);
        }
        else if (image is not null)
        {
            throw new ArgumentException("A delete request cannot include a replacement image.", nameof(image));
        }

        var now = _timeProvider.GetUtcNow().UtcDateTime;
        try
        {
            var created = await Repository.CreateChangeRequestAsync(
                new CreateCheckpointChangeRequestData(
                    Guid.CreateVersion7(),
                    checkpointId,
                    userId,
                    requestType,
                    requestType == "update" ? request.CheckpointName!.Trim() : null,
                    requestType == "update" ? NormalizeDescription(request.Description) : null,
                    requestType == "update" ? request.Latitude : null,
                    requestType == "update" ? request.Longitude : null,
                    requestType == "update" ? NormalizeRisk(request.RiskLevel!) : null,
                    storedImage?.FileName,
                    storedImage is null ? null : userId,
                    now),
                cancellationToken);
            return ToChangeRequestResponse(created, userId);
        }
        catch
        {
            if (storedImage is not null)
                await FileStorage.DeleteAsync(userId, storedImage.FileName, CancellationToken.None);
            throw;
        }
    }

    public async Task<IReadOnlyList<CheckpointChangeRequestResponse>> GetPendingCheckpointChangeRequestsAsync(
        CancellationToken cancellationToken = default)
    {
        var requests = await Repository.GetPendingChangeRequestsAsync(cancellationToken);
        return requests.Select(item => ToChangeRequestResponse(item)).ToArray();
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
            await PublishChangedAsync(ToResponse(result.Checkpoint), result.WasPublic, cancellationToken);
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

    private ICheckpointRepository Repository => _checkpointRepository
        ?? throw new InvalidOperationException("Checkpoint persistence is not configured.");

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
        checkpoint.UpdatedAt);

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
            ToResponse(request.Checkpoint, currentUserId));

    private static void ValidateCommon(string name, double latitude, double longitude, string riskLevel)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > 150)
            throw new ArgumentException("Checkpoint name must contain 1 to 150 characters.", nameof(name));
        ValidateCoordinate(latitude, longitude, "checkpoint location");
        if (!RiskLevels.Contains(riskLevel.Trim()))
            throw new ArgumentException("Risk level is invalid.", nameof(riskLevel));
    }

    private static void ValidateCoordinate(double latitude, double longitude, string label)
    {
        if (!double.IsFinite(latitude) || latitude is < -90 or > 90
            || !double.IsFinite(longitude) || longitude is < -180 or > 180)
            throw new ArgumentException($"The {label} coordinates are invalid.");
    }

    private static string NormalizeRisk(string value) => value.Trim().ToLowerInvariant();

    private Task PublishChangedAsync(
        CheckpointResponse checkpoint,
        bool wasPublic,
        CancellationToken cancellationToken) =>
        _realtimePublisher?.PublishChangedAsync(checkpoint, wasPublic, cancellationToken)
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
}
