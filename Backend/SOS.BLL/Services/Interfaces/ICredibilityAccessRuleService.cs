using SOS.BLL.DTOs.Credibility;

namespace SOS.BLL.Services.Interfaces;

public interface ICredibilityAccessRuleService
{
    Task<IReadOnlyList<CredibilityAccessRuleDto>> GetAllAsync(Guid staffId,
        CancellationToken cancellationToken = default);
    Task<CredibilityAccessRuleDto> GetByIdAsync(Guid ruleId, Guid staffId,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyList<CredibilityAccessRuleHistoryDto>> GetHistoryAsync(Guid ruleId, Guid staffId,
        CancellationToken cancellationToken = default);
    Task<UpdateCredibilityAccessRuleResponse> UpdateAsync(Guid ruleId, Guid staffId,
        UpdateCredibilityAccessRuleRequest request, CancellationToken cancellationToken = default);
}
