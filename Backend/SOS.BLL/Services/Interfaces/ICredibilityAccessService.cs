using SOS.BLL.DTOs.Credibility;

namespace SOS.BLL.Services.Interfaces;

public interface ICredibilityAccessService
{
    Task<CredibilityAccessDecision> CheckAsync(
        Guid userId,
        string featureCode,
        CancellationToken cancellationToken = default);

    Task EnsureAllowedAsync(
        Guid userId,
        string featureCode,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<CredibilityAccessDecision>> GetCurrentAccessAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<CredibilityAccessStatusDto> GetAccessStatusAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<CredibilityAccessStatusDto> GetAccessPreviewAsync(
        Guid userId, int score, CancellationToken cancellationToken = default);

    Task<CredibilityAccessLease> CheckAndReserveUsageAsync(Guid userId, string featureCode, string requestId,
        CancellationToken cancellationToken = default);
    Task CompleteUsageAsync(Guid userId, string featureCode, string requestId,
        CancellationToken cancellationToken = default);
    Task ReleaseUsageAsync(Guid userId, string featureCode, string requestId,
        CancellationToken cancellationToken = default);
}
