using SOS.BLL.DTOs.Profile;

namespace SOS.BLL.Services.Interfaces;

public interface IMapCreatorProfileService
{
    Task<SosUserProfileResponse> GetAsync(string targetType, Guid targetId, Guid actorId,
        string loginType, string role, CancellationToken cancellationToken);
}
