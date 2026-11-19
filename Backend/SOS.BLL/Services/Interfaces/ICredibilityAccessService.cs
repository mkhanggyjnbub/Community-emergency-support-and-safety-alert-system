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
}
