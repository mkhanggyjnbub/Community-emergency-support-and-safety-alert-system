using SOS.BLL.DTOs.Credibility;

namespace SOS.BLL.Services.Interfaces;

public interface ICredibilityLevelChangeService
{
    Task<CredibilityLevelChangeDto?> NotifyIfLevelChangedAsync(
        Guid userId,
        int previousScore,
        int newScore,
        CancellationToken cancellationToken = default);
}
