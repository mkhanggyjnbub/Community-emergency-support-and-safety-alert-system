using SOS.BLL.DTOs.Violations;

namespace SOS.BLL.Services.Interfaces;

public interface IViolationEnforcementService
{
    Task<ViolationRecordResponseDto> ApplyAsync(
        Guid handledByStaffId,
        string actorRole,
        ApplyViolationRequestDto request,
        CancellationToken cancellationToken = default);

    Task<ViolationRecordResponseDto?> ApplyAutomaticAsync(
        Guid userId,
        string behaviorCode,
        string reason,
        string idempotencyKey,
        CancellationToken cancellationToken = default);
}
