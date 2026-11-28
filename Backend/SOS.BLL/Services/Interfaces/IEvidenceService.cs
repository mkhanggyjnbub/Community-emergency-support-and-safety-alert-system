using SOS.BLL.DTOs.Evidence;

namespace SOS.BLL.Services.Interfaces;

public interface IEvidenceService
{
    Task<EvidenceAccessStatusResponse> GetAccessStatusAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<EvidenceAccessStatusResponse> CreatePinAsync(CreateEvidencePinRequest request, CancellationToken cancellationToken = default);
    Task<EvidencePinVerificationResponse> ChangePinAsync(ChangeEvidencePinRequest request, CancellationToken cancellationToken = default);
    Task<EvidencePinVerificationResponse> SetAccessAsync(SetEvidenceAccessRequest request, CancellationToken cancellationToken = default);
    Task<EvidencePinVerificationResponse> VerifyPinAsync(VerifyEvidencePinRequest request, CancellationToken cancellationToken = default);
    Task<EvidenceFileUploadResult> UploadFileAsync(
        Guid userId,
        string pin,
        Stream content,
        string fileName,
        string? contentType,
        long fileSizeBytes,
        CancellationToken cancellationToken = default);
    Task<EvidenceFileDownloadResult?> DownloadFileAsync(
        Guid userId,
        string pin,
        string fileName,
        CancellationToken cancellationToken = default);
    Task DeleteUploadedFileAsync(
        Guid userId,
        string pin,
        string fileName,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyList<EvidenceResponse>> GetAllAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<EvidenceDetailResponse> GetDetailAsync(Guid userId, Guid evidenceGroupId, string pin, CancellationToken cancellationToken = default);
    Task<EvidenceResponse> CreateAsync(CreateEvidenceRequest request, CancellationToken cancellationToken = default);
    Task<EvidenceResponse> UpdateAsync(Guid evidenceGroupId, UpdateEvidenceRequest request, CancellationToken cancellationToken = default);
    Task<bool> DeleteAsync(Guid userId, Guid evidenceGroupId, string pin, CancellationToken cancellationToken = default);
}

public sealed record EvidenceFileUploadResult(
    string FileName,
    long FileSizeBytes,
    string MediaType);

public sealed record EvidenceFileDownloadResult(
    byte[] Bytes,
    string ContentType);
