using SOS.BLL.DTOs.Profile;

namespace SOS.BLL.Services.Interfaces;

public interface ISosProfileService
{
    Task<SosUserProfileResponse> GetAsync(Guid sosId, Guid actorId, string loginType, string role,
        Guid? notificationId = null, CancellationToken cancellationToken = default);
}
