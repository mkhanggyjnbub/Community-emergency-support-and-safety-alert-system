using FirebaseAdmin;
using FirebaseAdmin.Messaging;
using Google.Apis.Auth.OAuth2;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SOS.DAL.ExternalServices.Interfaces;
using SOS.DAL.ExternalServices.Options;
using SOS.DAL.Repositories.Interfaces;

namespace SOS.DAL.ExternalServices.Firebase;

public sealed class FirebaseAdminNotificationPushSender(
    IOptions<FirebaseMessagingOptions> options,
    ILoginDeviceRepository devices,
    ILogger<FirebaseAdminNotificationPushSender> logger) : INotificationPushSender
{
    private const string AppName = "community-sos-push";
    private const int BatchSize = 500;
    private const int MaxAttempts = 3;
    private static readonly object AppLock = new();

    public async Task SendStaffNotificationAsync(IReadOnlyList<string> tokens, Guid notificationId,
        CancellationToken cancellationToken = default)
    {
        var messaging = GetMessaging();
        var invalidTokens = new List<string>();
        foreach (var batch in tokens.Chunk(BatchSize))
        {
            var response = await messaging.SendEachForMulticastAsync(new MulticastMessage
            {
                Tokens = batch,
                Notification = new FirebaseAdmin.Messaging.Notification
                {
                    Title = "Community SOS Staff",
                    Body = "You have a new notification."
                },
                Data = new Dictionary<string, string> { ["staffNotificationId"] = notificationId.ToString() },
                Android = new AndroidConfig
                {
                    Priority = Priority.High,
                    Notification = new AndroidNotification
                    {
                        ChannelId = "staff_notifications",
                        Priority = NotificationPriority.HIGH,
                        Visibility = NotificationVisibility.PRIVATE,
                        Icon = "ic_stat_notification",
                        Tag = notificationId.ToString()
                    }
                },
                Apns = new ApnsConfig { Aps = new Aps { Sound = "default" } }
            }, cancellationToken);

            for (var index = 0; index < batch.Length; index++)
            {
                if (response.Responses[index].Exception?.MessagingErrorCode is
                    MessagingErrorCode.Unregistered or MessagingErrorCode.SenderIdMismatch)
                    invalidTokens.Add(batch[index]);
            }
            if (response.FailureCount > 0)
                logger.LogWarning("Staff push notification {NotificationId} failed for {Count} installation(s).",
                    notificationId, response.FailureCount);
        }

        if (invalidTokens.Count > 0)
            await devices.ClearInvalidPushTokensAsync(invalidTokens, cancellationToken);
    }

    public Task SendDeviceLoginApprovalAsync(string token, Guid requestId, DateTime createdAt, CancellationToken cancellationToken) =>
        GetMessaging().SendAsync(new Message
        {
            Token = token,
            Notification = new FirebaseAdmin.Messaging.Notification
            {
                Title = "Yêu cầu đăng nhập từ thiết bị khác",
                Body = "Mở Community SOS để xác nhận đó có phải là bạn không."
            },
            Data = new Dictionary<string, string>
            {
                ["notificationId"] = requestId.ToString(),
                ["notificationType"] = "device_login_approval",
                ["createdAt"] = createdAt.ToUniversalTime().ToString("O")
            },
            Android = new AndroidConfig { TimeToLive = TimeSpan.FromMinutes(10) }
        }, cancellationToken);

    public async Task<PushSendResult> SendEmergencyAsync(
        IReadOnlyCollection<string> tokens, Guid notificationId,
        string title, string content, string senderName, string senderRole, DateTime createdAt,
        string notificationType = "emergency", CancellationToken cancellationToken = default,
        string? targetType = null, Guid? targetId = null)
    {
        var uniqueTokens = tokens.Where(token => !string.IsNullOrWhiteSpace(token))
            .Distinct(StringComparer.Ordinal).ToArray();
        if (uniqueTokens.Length == 0) return new PushSendResult(0, 0, null);

        FirebaseMessaging messaging;
        try
        {
            messaging = GetMessaging();
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "Firebase Admin SDK is unavailable for notification {NotificationId}.", notificationId);
            return new PushSendResult(0, uniqueTokens.Length, "Firebase Cloud Messaging is not configured.");
        }

        var data = new Dictionary<string, string>
        {
            ["notificationId"] = notificationId.ToString(),
            ["notificationType"] = notificationType,
            ["title"] = title,
            ["content"] = content,
            ["senderName"] = senderName,
            ["senderRole"] = senderRole,
            ["createdAt"] = createdAt.ToUniversalTime().ToString("O")
        };
        if (!string.IsNullOrWhiteSpace(targetType)) data["targetType"] = targetType;
        if (targetId.HasValue) data["targetId"] = targetId.Value.ToString();

        var accepted = 0;
        var failed = 0;
        var invalidTokens = new HashSet<string>(StringComparer.Ordinal);
        foreach (var batch in uniqueTokens.Chunk(BatchSize))
        {
            var pending = batch.ToList();
            for (var attempt = 1; pending.Count > 0 && attempt <= MaxAttempts; attempt++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                try
                {
                    var response = await messaging.SendEachForMulticastAsync(new MulticastMessage
                    {
                        Tokens = pending,
                        Notification = new FirebaseAdmin.Messaging.Notification { Title = title, Body = content },
                        Data = data,
                        Android = new AndroidConfig
                        {
                            Priority = Priority.High,
                            Notification = new AndroidNotification
                            {
                                ChannelId = "emergency_alerts",
                                Priority = NotificationPriority.HIGH,
                                Visibility = NotificationVisibility.PUBLIC,
                                Icon = "ic_stat_notification"
                            }
                        }
                    }, cancellationToken);
                    var retry = new List<string>();
                    for (var index = 0; index < pending.Count; index++)
                    {
                        var result = response.Responses[index];
                        if (result.IsSuccess) { accepted++; continue; }
                        var errorCode = result.Exception?.MessagingErrorCode;
                        if (errorCode is MessagingErrorCode.Unregistered or MessagingErrorCode.SenderIdMismatch)
                            invalidTokens.Add(pending[index]);
                        if (attempt < MaxAttempts && IsTransient(errorCode)) retry.Add(pending[index]);
                        else if (!IsTransient(errorCode) || attempt == MaxAttempts) failed++;
                    }
                    pending = retry;
                }
                catch (FirebaseMessagingException exception) when (attempt < MaxAttempts && IsTransient(exception.MessagingErrorCode))
                {
                    logger.LogWarning("Temporary FCM failure for notification {NotificationId}; retry {Attempt} of {MaxAttempts}.",
                        notificationId, attempt + 1, MaxAttempts);
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    logger.LogWarning(exception, "FCM batch failed for notification {NotificationId}.", notificationId);
                    failed += pending.Count;
                    pending.Clear();
                }
                if (pending.Count > 0 && attempt < MaxAttempts)
                    await Task.Delay(TimeSpan.FromMilliseconds(250 * (1 << (attempt - 1))), cancellationToken);
            }
        }

        if (invalidTokens.Count > 0)
        {
            try { await devices.ClearInvalidPushTokensAsync(invalidTokens.ToArray(), cancellationToken); }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                logger.LogWarning(exception, "Could not clear invalid FCM tokens after notification {NotificationId}.", notificationId);
            }
        }
        return new PushSendResult(accepted, failed, failed > 0 ? "Some FCM requests failed." : null);
    }

    private FirebaseMessaging GetMessaging()
    {
        var projectId = options.Value.ProjectId;
        var credentialPath = Environment.GetEnvironmentVariable("GOOGLE_APPLICATION_CREDENTIALS");
        if (string.IsNullOrWhiteSpace(projectId) || string.IsNullOrWhiteSpace(credentialPath) ||
            !File.Exists(credentialPath))
            throw new InvalidOperationException("Firebase project ID or application credentials are missing.");
        lock (AppLock)
        {
            var app = FirebaseApp.GetInstance(AppName) ?? FirebaseApp.Create(new AppOptions
            {
                Credential = GoogleCredential.GetApplicationDefault(),
                ProjectId = projectId
            }, AppName);
            return FirebaseMessaging.GetMessaging(app);
        }
    }

    private static bool IsTransient(MessagingErrorCode? code) =>
        code is MessagingErrorCode.Unavailable or MessagingErrorCode.Internal or MessagingErrorCode.QuotaExceeded;
}
