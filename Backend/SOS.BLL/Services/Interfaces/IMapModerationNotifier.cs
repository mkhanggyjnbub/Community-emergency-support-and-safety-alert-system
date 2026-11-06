using SOS.BLL.DTOs.Notifications;

namespace SOS.BLL.Services.Interfaces;

public interface IMapModerationNotifier
{
    Task NotifyMapModerationRequestAsync(
        Guid requesterUserId,
        string targetType,
        Guid targetId,
        string targetName,
        string requestType,
        CancellationToken cancellationToken = default);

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
