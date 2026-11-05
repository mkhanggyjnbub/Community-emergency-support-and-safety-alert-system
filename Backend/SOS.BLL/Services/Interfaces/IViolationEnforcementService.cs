using SOS.BLL.DTOs.Violations;

namespace SOS.BLL.Services.Interfaces;

public interface IViolationEnforcementService
{
    Task<ViolationRecordResponseDto> ApplyAsync(
        Guid handledByStaffId,
        string actorRole,
        ApplyViolationRequestDto request,
        CancellationToken cancellationToken = default);
}
