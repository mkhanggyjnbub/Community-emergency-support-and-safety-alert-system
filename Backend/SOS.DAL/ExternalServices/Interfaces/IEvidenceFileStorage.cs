namespace SOS.DAL.ExternalServices.Interfaces;

public interface IEvidenceFileStorage
{
    Task<EvidenceStoredFile> UploadAsync(
        Guid userId,
        Stream content,
        string fileName,
        string? contentType,
        long fileSizeBytes,
        CancellationToken cancellationToken = default);

    Task<EvidenceFileContent?> DownloadAsync(
        Guid userId,
        string fileName,
        CancellationToken cancellationToken = default);

    Task DeleteAsync(
        Guid userId,
        string fileName,
        CancellationToken cancellationToken = default);
}

public sealed record EvidenceStoredFile(
    string FileName,
    long FileSizeBytes,
    string MediaType);

public sealed record EvidenceFileContent(
    byte[] Bytes,
    string ContentType);
