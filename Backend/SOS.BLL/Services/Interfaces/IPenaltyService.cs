using SOS.BLL.DTOs.Penalties;

namespace SOS.BLL.Services.Interfaces;

public interface IPenaltyService
{
    Task<PenaltyListDto> GetAsync(
        PenaltyQueryDto query,
        bool includeInactive,
        CancellationToken cancellationToken = default);

    Task<PenaltyDto> GetByIdAsync(
        Guid penaltyId,
        bool includeInactive,
        CancellationToken cancellationToken = default);

    Task<PenaltyDto> CreateAsync(
        CreatePenaltyDto request,
        Guid createdByStaffId,
        CancellationToken cancellationToken = default);

    Task<PenaltyDto> UpdateAsync(
        Guid penaltyId,
        UpdatePenaltyDto request,
        Guid updatedByStaffId,
        CancellationToken cancellationToken = default);

    Task<DeletePenaltyResultDto> DeleteAsync(
        Guid penaltyId,
        CancellationToken cancellationToken = default);
}
