using SOS.BLL.Services.Interfaces;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Interfaces;
using SOS.Shared.Constants;
using SOS.Shared.Contracts.Users;

namespace SOS.BLL.Services.Implementations;

public sealed class UserService : IUserService
{
    private readonly IUserRepository _userRepository;
    private readonly TimeProvider _timeProvider;

    public UserService(IUserRepository userRepository, TimeProvider timeProvider)
    {
        _userRepository = userRepository;
        _timeProvider = timeProvider;
    }

    public async Task<IReadOnlyList<UserAccountResponse>> GetAllAsync(
        CancellationToken cancellationToken = default) =>
        (await _userRepository.GetAllAsync(cancellationToken))
            .OrderByDescending(user => user.CreatedAt)
            .Select(ToResponse)
            .ToArray();

    public async Task<UserAccountResponse> GetByIdAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        ValidateId(userId);
        var user = await _userRepository.GetByIdAsync([userId], cancellationToken)
            ?? throw new KeyNotFoundException("User not found.");
        return ToResponse(user);
    }

    public async Task<UserAccountResponse> UpdateStatusAsync(
        Guid userId,
        string status,
        CancellationToken cancellationToken = default)
    {
        ValidateId(userId);
        var normalizedStatus = AccountConstants.NormalizeStatus(status);
        var user = await _userRepository.GetByIdAsync([userId], cancellationToken)
            ?? throw new KeyNotFoundException("User not found.");

        user.Status = normalizedStatus;
        user.UpdatedAt = _timeProvider.GetUtcNow().UtcDateTime;
        _userRepository.Update(user);
        await _userRepository.SaveChangesAsync(cancellationToken);
        return ToResponse(user);
    }

    private static void ValidateId(Guid userId)
    {
        if (userId == Guid.Empty)
            throw new ArgumentException("A user ID is required.", nameof(userId));
    }

    private static UserAccountResponse ToResponse(AppUser user) => new()
    {
        UserId = user.AppUserId,
        ConnectionCode = user.ConnectionCode,
        UserType = user.UserType,
        CredibilityScore = user.CredibilityScore,
        Email = user.Email,
        PhoneNumber = user.PhoneNumber,
        FullName = user.FullName,
        AvatarUrl = user.AvatarUrl,
        Status = user.Status,
        SupporterStatus = user.SupporterStatus,
        EmailVerifiedAt = user.EmailVerifiedAt,
        CreatedAt = user.CreatedAt,
        UpdatedAt = user.UpdatedAt
    };
}
