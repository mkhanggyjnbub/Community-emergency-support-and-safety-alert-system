using SOS.BLL.DTOs.Map;

namespace SOS.BLL.Services.Interfaces;

public interface IMapService
{
    MapProviderConfigurationResponse GetProviderConfiguration();

    Task<MapAiAnalysisResponse> GetMapAiAnalysisAsync(
        string targetType,
        Guid targetId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<MapPlaceSuggestionResponse>> SearchPlacesAsync(
        string? query,
        CancellationToken cancellationToken = default);

    Task<MapPlaceDetailResponse?> GetPlaceDetailAsync(
        string? refId,
        CancellationToken cancellationToken = default);

    Task<MapPlaceDetailResponse?> ReverseGeocodeAsync(
        double latitude,
        double longitude,
        CancellationToken cancellationToken = default);

    Task<MapDirectionsResponse?> GetDirectionsAsync(
        MapDirectionsRequest request,
        CancellationToken cancellationToken = default);

    Task<SafeMapDirectionsResponse?> GetSafeDirectionsAsync(
        MapDirectionsRequest request,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<CheckpointResponse>> GetCheckpointsAsync(
        bool includeUnapproved = false,
        CancellationToken cancellationToken = default);

    Task<CheckpointResponse?> GetCheckpointAsync(
        Guid checkpointId,
        bool includeUnapproved = false,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<CheckpointResponse>> GetOwnedCheckpointsAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<CheckpointResponse> CreateCheckpointAsync(
        Guid userId,
        CreateCheckpointRequest request,
        Stream image,
        string imageFileName,
        string? imageContentType,
        long imageSizeBytes,
        CancellationToken cancellationToken = default);

    Task<CheckpointResponse> CreateManagedCheckpointAsync(
        Guid staffId,
        CreateManagedCheckpointRequest request,
        Stream? image,
        string? imageFileName,
        string? imageContentType,
        long imageSizeBytes,
        CancellationToken cancellationToken = default);

    Task<CheckpointResponse> UpdateCheckpointAsync(
        Guid checkpointId,
        Guid reviewerStaffId,
        UpdateCheckpointRequest request,
        Stream? image,
        string? imageFileName,
        string? imageContentType,
        long imageSizeBytes,
        CancellationToken cancellationToken = default);

    Task<CheckpointResponse> UpdateOwnedPrivateCheckpointAsync(
        Guid checkpointId,
        Guid userId,
        UpdateCheckpointRequest request,
        CancellationToken cancellationToken = default);

    Task<bool> DeleteCheckpointAsync(
        Guid checkpointId,
        CancellationToken cancellationToken = default);

    Task<bool> DeleteOwnedPrivateCheckpointAsync(
        Guid checkpointId,
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<CheckpointChangeRequestResponse> CreateCheckpointChangeRequestAsync(
        Guid checkpointId,
        Guid userId,
        CreateCheckpointChangeRequest request,
        Stream? image,
        string? imageFileName,
        string? imageContentType,
        long imageSizeBytes,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<CheckpointChangeRequestResponse>> GetPendingCheckpointChangeRequestsAsync(
        CancellationToken cancellationToken = default);

    Task<CheckpointChangeRequestResponse> ReviewCheckpointChangeRequestAsync(
        Guid changeRequestId,
        Guid reviewerStaffId,
        ReviewCheckpointChangeRequest request,
        CancellationToken cancellationToken = default);

    Task<CheckpointImageResponse?> GetCheckpointChangeRequestImageAsync(
        Guid changeRequestId,
        CancellationToken cancellationToken = default);

    Task<CheckpointImageResponse?> GetCheckpointImageAsync(
        Guid checkpointId,
        bool includeUnapproved = false,
        Guid? requestingUserId = null,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<DangerousRouteResponse>> GetDangerousRoutesAsync(
        bool includeUnapproved = false,
        CancellationToken cancellationToken = default);

    Task<DangerousRouteResponse?> GetDangerousRouteAsync(
        Guid routeId,
        bool includeUnapproved = false,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<DangerousRouteResponse>> GetOwnedDangerousRoutesAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<DangerousRouteResponse> CreateDangerousRouteAsync(
        Guid userId,
        CreateDangerousRouteRequest request,
        Stream image,
        string imageFileName,
        string? imageContentType,
        long imageSizeBytes,
        CancellationToken cancellationToken = default);

    Task<DangerousRouteResponse> CreateManagedDangerousRouteAsync(
        Guid staffId,
        CreateManagedDangerousRouteRequest request,
        Stream? image,
        string? imageFileName,
        string? imageContentType,
        long imageSizeBytes,
        CancellationToken cancellationToken = default);

    Task<DangerousRouteResponse> UpdateDangerousRouteAsync(
        Guid routeId,
        Guid reviewerStaffId,
        UpdateDangerousRouteRequest request,
        Stream? image,
        string? imageFileName,
        string? imageContentType,
        long imageSizeBytes,
        CancellationToken cancellationToken = default);

    Task<DangerousRouteResponse> UpdateOwnedPrivateDangerousRouteAsync(
        Guid routeId,
        Guid userId,
        UpdateDangerousRouteRequest request,
        CancellationToken cancellationToken = default);

    Task<bool> DeleteDangerousRouteAsync(
        Guid routeId,
        CancellationToken cancellationToken = default);

    Task<bool> DeleteOwnedPrivateDangerousRouteAsync(
        Guid routeId,
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<CheckpointImageResponse?> GetDangerousRouteImageAsync(
        Guid routeId,
        bool includeUnapproved = false,
        Guid? requestingUserId = null,
        CancellationToken cancellationToken = default);

    Task<DangerousRouteChangeRequestResponse> CreateDangerousRouteChangeRequestAsync(
        Guid routeId,
        Guid userId,
        CreateDangerousRouteChangeRequest request,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<DangerousRouteChangeRequestResponse>> GetPendingDangerousRouteChangeRequestsAsync(
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<DangerousRouteModerationRequestResponse>> GetPendingDangerousRouteModerationRequestsAsync(
        CancellationToken cancellationToken = default);

    Task<DangerousRouteChangeRequestResponse> ReviewDangerousRouteChangeRequestAsync(
        Guid changeRequestId,
        Guid reviewerStaffId,
        ReviewDangerousRouteChangeRequest request,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<DangerZoneResponse>> GetDangerZonesAsync(
        bool includeUnapproved = false,
        CancellationToken cancellationToken = default);

    Task<DangerZoneResponse?> GetDangerZoneAsync(
        Guid zoneId,
        bool includeUnapproved = false,
        CancellationToken cancellationToken = default);

    Task<DangerZoneResponse> CreateDangerZoneAsync(
        Guid staffId,
        CreateDangerZoneRequest request,
        Stream? image,
        string? imageFileName,
        string? imageContentType,
        long imageSizeBytes,
        CancellationToken cancellationToken = default);

    Task<DangerZoneResponse> UpdateDangerZoneAsync(
        Guid zoneId,
        Guid staffId,
        UpdateDangerZoneRequest request,
        Stream? image,
        string? imageFileName,
        string? imageContentType,
        long imageSizeBytes,
        CancellationToken cancellationToken = default);

    Task<CheckpointImageResponse?> GetDangerZoneImageAsync(
        Guid zoneId,
        bool includeUnapproved = false,
        CancellationToken cancellationToken = default);

    Task<bool> DeleteDangerZoneAsync(
        Guid zoneId,
        CancellationToken cancellationToken = default);

    Task<SafetyVerificationResponse> SubmitSafetyVerificationAsync(
        Guid userId,
        SubmitSafetyVerificationRequest request,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<SafetyVerificationTargetResponse>> GetSubmittedSafetyVerificationsAsync(
        Guid userId,
        CancellationToken cancellationToken = default);
}
