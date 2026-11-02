namespace SOS.DAL.ExternalServices.Interfaces;

public interface INotificationPushSender
{
    Task<PushSendResult> SendEmergencyAsync(
        IReadOnlyCollection<string> tokens, Guid notificationId,
        string title, string content, DateTime createdAt,
        CancellationToken cancellationToken = default);
}

public sealed record PushSendResult(int AcceptedCount, int FailedCount, string? Error);
