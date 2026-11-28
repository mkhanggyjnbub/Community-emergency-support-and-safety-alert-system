using SOS.BLL.DTOs.ViolationBehaviors;

namespace SOS.BLL.Services.Interfaces;

public interface IViolationBehaviorService
{
    Task<ViolationBehaviorListDto> GetAsync(
        ViolationBehaviorQueryDto query,
        bool includeInactive,
        CancellationToken cancellationToken = default);

    Task<ViolationBehaviorDto> GetByIdAsync(
        Guid behaviorId,
        bool includeInactive,
        CancellationToken cancellationToken = default);

    Task<ViolationBehaviorDto> CreateAsync(
        CreateViolationBehaviorDto request,
        CancellationToken cancellationToken = default);

    Task<ViolationBehaviorDto> UpdateAsync(
        Guid behaviorId,
        UpdateViolationBehaviorDto request,
        CancellationToken cancellationToken = default);

    Task<DeleteViolationBehaviorResultDto> DeleteAsync(
        Guid behaviorId,
        CancellationToken cancellationToken = default);
}
