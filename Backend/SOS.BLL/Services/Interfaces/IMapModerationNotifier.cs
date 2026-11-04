using SOS.BLL.DTOs.Notifications;

namespace SOS.BLL.Services.Interfaces;

public interface IMapModerationNotifier
{
    Task<NotificationResponse> NotifyMapModerationResultAsync(
        Guid reviewerStaffId,
        Guid recipientUserId,
        string targetType,
        Guid targetId,
        string targetName,
        bool approved,
        string? reviewNote = null,
        string? changeRequestType = null,
        CancellationToken cancellationToken = default);
}
