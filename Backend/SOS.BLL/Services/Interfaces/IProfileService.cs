using SOS.Shared.Contracts.Profile;

namespace SOS.BLL.Services.Interfaces;

public interface IProfileService
{
    Task<ProfileResponse> GetProfileAsync(Guid userId, string loginType, CancellationToken cancellationToken = default);
    Task<ProfileResponse> UpdateProfileAsync(Guid userId, string loginType, string? fullName, string? phoneNumber, string? gender, DateOnly? dateOfBirth, string? address, Stream? avatarStream, string? avatarFileName, long avatarSizeBytes, CancellationToken cancellationToken = default);
}
