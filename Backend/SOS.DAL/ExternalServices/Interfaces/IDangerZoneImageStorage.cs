namespace SOS.DAL.ExternalServices.Interfaces;

public interface IDangerZoneImageStorage
{
    Task UploadAsync(
        Guid zoneId,
        Stream content,
        string fileName,
        string? contentType,
        long fileSizeBytes,
        CancellationToken cancellationToken = default);

    Task<EvidenceFileContent?> DownloadAsync(
        Guid zoneId,
        CancellationToken cancellationToken = default);

    Task DeleteAsync(
        Guid zoneId,
        CancellationToken cancellationToken = default);
}
