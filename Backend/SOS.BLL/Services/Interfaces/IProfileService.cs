using SOS.BLL.DTOs.Profile;

namespace SOS.BLL.Services.Interfaces;

public interface IProfileService
{
    Task<ProfileResponse> GetProfileAsync(Guid userId, string loginType, CancellationToken cancellationToken = default);
    Task<ProfileResponse> UpdateProfileAsync(Guid userId, string loginType, UpdateProfileRequest request, CancellationToken cancellationToken = default);
    Task<UserProfileResponse> UpdateSupportAvailabilityAsync(Guid userId, string loginType, bool isAvailable, CancellationToken cancellationToken = default);
    Task UpdateSupportLocationAsync(Guid userId, string loginType, UpdateSupportLocationRequest request, CancellationToken cancellationToken = default);
}
