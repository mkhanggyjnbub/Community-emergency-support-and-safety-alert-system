using SOS.BLL.Services.Interfaces;
using SOS.BLL.Mappings;
using SOS.DAL.ExternalServices.Interfaces;
using SOS.BLL.DTOs.Map;
using SOS.DAL.ExternalServices.Models;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Interfaces;

namespace SOS.BLL.Services.Implementations;

public sealed class MapService : IMapService
{
    private readonly IMapProviderConfiguration _providerConfiguration;
    private readonly IMapPlacesClient _mapPlacesClient;
    private readonly ICheckpointRepository? _checkpointRepository;
    private readonly IEvidenceFileStorage? _fileStorage;
    private readonly TimeProvider _timeProvider;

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
        TimeProvider? timeProvider = null)
    {
        _providerConfiguration = providerConfiguration;
        _mapPlacesClient = mapPlacesClient;
        _checkpointRepository = checkpointRepository;
        _fileStorage = fileStorage;
        _timeProvider = timeProvider ?? TimeProvider.System;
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
        return checkpoints.Select(ToResponse).ToArray();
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
            false,
            cancellationToken);
        return checkpoint is null ? null : ToResponse(checkpoint);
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

        var existing = await Repository.FirstOrDefaultAsync(
            item => item.ClientRequestId == request.ClientRequestId,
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
        var checkpoint = new Checkpoint
        {
            CheckpointId = Guid.CreateVersion7(),
            ClientRequestId = request.ClientRequestId,
            CheckpointName = request.CheckpointName.Trim(),
            Description = NormalizeDescription(request.Description),
            Location = CreatePoint(request.Latitude, request.Longitude),
            RiskLevel = NormalizeRisk(request.RiskLevel),
            Status = "pending",
            CreatedByAppUserId = userId,
            ImageFileName = stored.FileName,
            ImageOwnerId = userId,
            CreatedAt = now,
            UpdatedAt = now
        };
        try
        {
            await Repository.AddAsync(checkpoint, cancellationToken);
            await Repository.SaveChangesAsync(cancellationToken);
            return ToResponse(checkpoint);
        }
        catch
        {
            await FileStorage.DeleteAsync(userId, stored.FileName, CancellationToken.None);
            throw;
        }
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
        var checkpoint = new Checkpoint
        {
            CheckpointId = Guid.CreateVersion7(),
            CheckpointName = request.CheckpointName.Trim(),
            Description = NormalizeDescription(request.Description),
            Location = CreatePoint(request.Latitude, request.Longitude),
            RiskLevel = NormalizeRisk(request.RiskLevel),
            Status = status,
            CreatedByStaffId = staffId,
            ReviewedByStaffId = status == "pending" ? null : staffId,
            ImageFileName = storedImage?.FileName,
            ImageOwnerId = storedImage is null ? null : staffId,
            CreatedAt = now,
            UpdatedAt = now
        };
        try
        {
            await Repository.AddAsync(checkpoint, cancellationToken);
            await Repository.SaveChangesAsync(cancellationToken);
            return ToResponse(checkpoint);
        }
        catch
        {
            if (storedImage is not null)
                await FileStorage.DeleteAsync(staffId, storedImage.FileName, CancellationToken.None);
            throw;
        }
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
        var checkpoint = await Repository.GetDetailAsync(
            checkpointId,
            true,
            true,
            cancellationToken) ?? throw new KeyNotFoundException();
        var storedImage = await UploadOptionalCheckpointImageAsync(
            reviewerStaffId,
            image,
            imageFileName,
            imageContentType,
            imageSizeBytes,
            cancellationToken);
        var previousImageOwnerId = checkpoint.ImageOwnerId;
        var previousImageFileName = checkpoint.ImageFileName;
        try
        {
            checkpoint.CheckpointName = request.CheckpointName.Trim();
            checkpoint.Description = NormalizeDescription(request.Description);
            checkpoint.Location = CreatePoint(request.Latitude, request.Longitude);
            checkpoint.RiskLevel = NormalizeRisk(request.RiskLevel);
            checkpoint.Status = status;
            checkpoint.ReviewedByStaffId = reviewerStaffId;
            if (storedImage is not null)
            {
                checkpoint.ImageFileName = storedImage.FileName;
                checkpoint.ImageOwnerId = reviewerStaffId;
            }
            checkpoint.UpdatedAt = _timeProvider.GetUtcNow().UtcDateTime;
            await Repository.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            if (storedImage is not null)
                await FileStorage.DeleteAsync(reviewerStaffId, storedImage.FileName, CancellationToken.None);
            throw;
        }
        if (storedImage is not null
            && previousImageOwnerId is { } ownerId
            && previousImageFileName is { } fileName)
            await FileStorage.DeleteAsync(ownerId, fileName, cancellationToken);
        return ToResponse(checkpoint);
    }

    public async Task<bool> DeleteCheckpointAsync(
        Guid checkpointId,
        CancellationToken cancellationToken = default)
    {
        var checkpoint = await Repository.GetDetailAsync(
            checkpointId,
            true,
            true,
            cancellationToken);
        if (checkpoint is null) return false;
        Repository.Delete(checkpoint);
        await Repository.SaveChangesAsync(cancellationToken);
        if (checkpoint.ImageOwnerId is { } ownerId && checkpoint.ImageFileName is { } fileName)
            await FileStorage.DeleteAsync(ownerId, fileName, cancellationToken);
        return true;
    }

    public async Task<CheckpointImageResponse?> GetCheckpointImageAsync(
        Guid checkpointId,
        bool includeUnapproved = false,
        CancellationToken cancellationToken = default)
    {
        var checkpoint = await Repository.GetDetailAsync(
            checkpointId,
            includeUnapproved,
            false,
            cancellationToken);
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

    private static CheckpointResponse ToResponse(Checkpoint checkpoint) => new(
        checkpoint.CheckpointId,
        checkpoint.CheckpointName,
        checkpoint.Description,
        checkpoint.Location.Y,
        checkpoint.Location.X,
        checkpoint.RiskLevel,
        checkpoint.Status,
        checkpoint.ImageFileName is null ? null : $"/map/checkpoints/{checkpoint.CheckpointId}/image",
        checkpoint.CreatedByAppUser?.FullName ?? checkpoint.CreatedByStaff?.FullName,
        checkpoint.CreatedAt,
        checkpoint.UpdatedAt);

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

    private static NetTopologySuite.Geometries.Point CreatePoint(double latitude, double longitude) =>
        new(longitude, latitude) { SRID = 4326 };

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
