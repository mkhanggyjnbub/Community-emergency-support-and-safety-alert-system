using SOS.Shared.Contracts.Staff;

namespace SOS.BLL.Services.Interfaces;

public interface IStaffService
{
    Task<IReadOnlyList<StaffAccountResponse>> GetAllAsync(
        CancellationToken cancellationToken = default);

    Task<StaffAccountResponse> GetByIdAsync(
        Guid staffId,
        CancellationToken cancellationToken = default);

    Task<StaffAccountResponse> CreateAsync(
        Guid createdByStaffId,
        CreateStaffRequest request,
        CancellationToken cancellationToken = default);

    Task<StaffAccountResponse> UpdateAsync(
        Guid actingStaffId,
        Guid staffId,
        UpdateStaffRequest request,
        CancellationToken cancellationToken = default);

    Task<StaffAccountResponse> UpdateStatusAsync(
        Guid actingStaffId,
        Guid staffId,
        string status,
        CancellationToken cancellationToken = default);
}
