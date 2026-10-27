using SOS.BLL.DTOs.Profile;
using SOS.BLL.Services.Interfaces;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Interfaces;
using SOS.Shared.Constants;

namespace SOS.BLL.Services.Implementations;

public sealed class SosProfileService(ISosRequestRepository requests, IUserRepository users,
    INotificationRepository notifications, IGenericRepository<EkycVerification> verifications,
    ISosRequestService sos) : ISosProfileService
{
    public async Task<SosUserProfileResponse> GetAsync(Guid sosId, Guid actorId, string loginType, string role,
        Guid? notificationId = null, CancellationToken cancellationToken = default)
    {
        // Return the same not-found result for an unknown SOS and an unrelated viewer.
        var missing = new KeyNotFoundException("SOS profile is unavailable.");
        if (actorId == Guid.Empty || loginType is not ("USER" or "STAFF")) throw missing;
        var request = await requests.GetByRequestIdAsync(sosId, cancellationToken) ?? throw missing;
        var allowed = loginType == "USER" && request.RequesterUserId == actorId;
        if (!allowed && notificationId.HasValue)
        {
            var recipient = await notifications.GetRecipientNotificationAsync(notificationId.Value, actorId,
                loginType == "STAFF", cancellationToken);
            var notification = recipient?.Notification;
            allowed = notification is not null && notification.NotificationType == NotificationConstants.SosAlertType
                && notification.TargetType == NotificationConstants.SosRequestTarget && notification.TargetId == sosId
                && (notification.ExpiresAt is null || notification.ExpiresAt > DateTime.UtcNow);
        }
        if (!allowed && !notificationId.HasValue)
            allowed = (await sos.GetActiveForMapAsync(actorId, loginType, role, cancellationToken))
                .Any(item => item.SosRequestId == sosId);
        if (!allowed) throw missing;
        var user = await users.FirstOrDefaultAsync(u => u.AppUserId == request.RequesterUserId, cancellationToken) ?? throw missing;
        var verified = await verifications.ExistsAsync(v => v.AppUserId == user.AppUserId && v.Status == "approved", cancellationToken);
        var status = user.Status.ToLowerInvariant() switch
        {
            "active" => "Active",
            "suspended" or "suspend" => "Suspended",
            _ => "Inactive"
        };
        return new(user.AppUserId, user.FullName, user.AvatarUrl,
            string.Equals(user.UserType, "Supporter", StringComparison.OrdinalIgnoreCase) ? "Supporter" : "User",
            user.Address, verified, status);
    }
}
