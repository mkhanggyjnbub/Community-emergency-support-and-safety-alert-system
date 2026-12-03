namespace SOS.DAL.ExternalServices.Interfaces;

public interface INotificationPushSender
{
    Task<PushSendResult> SendEmergencyAsync(
        IReadOnlyCollection<string> tokens, Guid notificationId,
        string title, string content, string senderName, string senderRole, DateTime createdAt,
        string notificationType = "emergency",
        CancellationToken cancellationToken = default,
        string? targetType = null, Guid? targetId = null);
}

public sealed record PushSendResult(int AcceptedCount, int FailedCount, string? Error);
