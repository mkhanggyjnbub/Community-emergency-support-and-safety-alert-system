using SOS.BLL.DTOs.Profile;
using SOS.BLL.Services.Interfaces;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Interfaces;

namespace SOS.BLL.Services.Implementations;

public sealed class SosProfileService(ISosRequestRepository requests, IUserRepository users,
    IGenericRepository<EkycVerification> verifications) : ISosProfileService
{
    public async Task<SosUserProfileResponse> GetAsync(Guid sosId, Guid actorId, string loginType, string role,
        Guid? notificationId = null, CancellationToken cancellationToken = default)
    {
        // Mini profiles are available to all signed-in accounts, independently of SOS visibility.
        // This does not grant access to SOS locations, evidence or other rescue data.
        var missing = new KeyNotFoundException("SOS profile is unavailable.");
        if (actorId == Guid.Empty || loginType is not ("USER" or "STAFF")) throw missing;
        var request = await requests.GetByRequestIdAsync(sosId, cancellationToken) ?? throw missing;
        var user = await users.FirstOrDefaultAsync(u => u.AppUserId == request.RequesterUserId, cancellationToken) ?? throw missing;
        var verified = await verifications.ExistsAsync(v => v.AppUserId == user.AppUserId && v.Status == "approved", cancellationToken);
        return ToMiniProfile(user, verified);
    }

    internal static SosUserProfileResponse ToMiniProfile(AppUser user, bool verified) =>
        new(user.AppUserId, user.FullName, user.AvatarUrl,
            string.Equals(user.UserType, "Supporter", StringComparison.OrdinalIgnoreCase) ? "Supporter" : "User",
            user.Address, verified, ProfileStatus(user.Status));

    internal static string ProfileStatus(string status) => status.ToLowerInvariant() switch
    {
        "active" => "Active",
        "suspended" or "suspend" => "Suspended",
        _ => "Inactive"
    };
}
