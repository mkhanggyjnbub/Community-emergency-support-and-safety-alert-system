namespace SOS.DAL.ExternalServices.Interfaces;

public interface INotificationPushSender
{
    Task SendStaffNotificationAsync(IReadOnlyList<string> tokens, Guid notificationId,
        CancellationToken cancellationToken = default) => Task.CompletedTask;

    Task SendDeviceLoginApprovalAsync(string token, Guid requestId, DateTime createdAt, CancellationToken cancellationToken) =>
        Task.CompletedTask;

    Task<PushSendResult> SendEmergencyAsync(
        IReadOnlyCollection<string> tokens, Guid notificationId,
        string title, string content, string senderName, string senderRole, DateTime createdAt,
        string notificationType = "emergency",
        CancellationToken cancellationToken = default,
        string? targetType = null, Guid? targetId = null);
}

public sealed record PushSendResult(int AcceptedCount, int FailedCount, string? Error);
