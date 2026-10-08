using SOS.Shared.Contracts.Map;

namespace SOS.BLL.Services.Interfaces;

public interface IMapService
{
    MapProviderConfigurationResponse GetProviderConfiguration();

    Task<IReadOnlyList<MapPlaceSuggestionResponse>> SearchPlacesAsync(
        string? query,
        CancellationToken cancellationToken = default);

    Task<MapPlaceDetailResponse?> GetPlaceDetailAsync(
        string? refId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<CheckpointResponse>> GetCheckpointsAsync(
        bool includeUnapproved = false,
        CancellationToken cancellationToken = default);

    Task<CheckpointResponse?> GetCheckpointAsync(
        Guid checkpointId,
        bool includeUnapproved = false,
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

    Task<bool> DeleteCheckpointAsync(
        Guid checkpointId,
        CancellationToken cancellationToken = default);

    Task<CheckpointImageResponse?> GetCheckpointImageAsync(
        Guid checkpointId,
        bool includeUnapproved = false,
        CancellationToken cancellationToken = default);
}
