using SOS.Shared.Contracts.Users;

namespace SOS.BLL.Services.Interfaces;

public interface IUserService
{
    Task<IReadOnlyList<UserAccountResponse>> GetAllAsync(
        CancellationToken cancellationToken = default);

    Task<UserAccountResponse> GetByIdAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<UserAccountResponse> UpdateStatusAsync(
        Guid userId,
        string status,
        CancellationToken cancellationToken = default);
}
