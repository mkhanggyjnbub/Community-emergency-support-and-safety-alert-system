using System.Net.Http.Headers;
using System.Net.Http.Json;
using Google.Apis.Auth.OAuth2;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SOS.DAL.ExternalServices.Interfaces;
using SOS.DAL.ExternalServices.Options;

namespace SOS.DAL.ExternalServices.Implementations;

public sealed class FirebaseNotificationPushSender : INotificationPushSender
{
    private const string MessagingScope = "https://www.googleapis.com/auth/firebase.messaging";
    private readonly HttpClient _client;
    private readonly FirebaseMessagingOptions _options;
    private readonly ILogger<FirebaseNotificationPushSender> _logger;
    private readonly Lazy<GoogleCredential?> _credential;

    public FirebaseNotificationPushSender(
        HttpClient client,
        IOptions<FirebaseMessagingOptions> options,
        ILogger<FirebaseNotificationPushSender> logger)
    {
        _client = client;
        _options = options.Value;
        _logger = logger;
        _credential = new Lazy<GoogleCredential?>(CreateCredential);
    }

    public async Task<PushSendResult> SendEmergencyAsync(
        IReadOnlyCollection<string> tokens, Guid notificationId,
        string title, string content, string senderName, string senderRole, DateTime createdAt,
        string notificationType = "emergency",
        CancellationToken cancellationToken = default)
    {
        if (tokens.Count == 0) return new PushSendResult(0, 0, null);
        var credential = _credential.Value;
        if (credential is null || string.IsNullOrWhiteSpace(_options.ProjectId))
            return new PushSendResult(0, tokens.Count, "Firebase Cloud Messaging is not configured.");

        var accessToken = await credential.UnderlyingCredential
            .GetAccessTokenForRequestAsync(null, cancellationToken);
        var accepted = 0;
        var failed = 0;
        string? lastError = null;
        foreach (var token in tokens.Distinct(StringComparer.Ordinal))
        {
            using var request = new HttpRequestMessage(HttpMethod.Post,
                $"https://fcm.googleapis.com/v1/projects/{Uri.EscapeDataString(_options.ProjectId)}/messages:send");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
            request.Content = JsonContent.Create(new
            {
                message = new
                {
                    token,
                    notification = new { title, body = content },
                    data = new Dictionary<string, string>
                    {
                        ["notificationId"] = notificationId.ToString(),
                        ["notificationType"] = notificationType,
                        ["title"] = title,
                        ["content"] = content,
                        ["senderName"] = senderName,
                        ["senderRole"] = senderRole,
                        ["createdAt"] = createdAt.ToUniversalTime().ToString("O")
                    },
                    android = new
                    {
                        priority = "high",
                        notification = new { sound = "default" }
                    },
                    apns = new
                    {
                        payload = new
                        {
                            aps = new { sound = "default" }
                        }
                    }
                }
            });
            try
            {
                using var response = await _client.SendAsync(request, cancellationToken);
                if (response.IsSuccessStatusCode) accepted++;
                else
                {
                    failed++;
                    lastError = $"FCM accepted no message (HTTP {(int)response.StatusCode}).";
                    _logger.LogWarning("FCM rejected notification {NotificationId} for one registered device with status {StatusCode}.",
                        notificationId, (int)response.StatusCode);
                }
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                failed++;
                lastError = "FCM request failed.";
                _logger.LogWarning(exception, "FCM request failed for notification {NotificationId}.", notificationId);
            }
        }
        return new PushSendResult(accepted, failed, lastError);
    }

    private GoogleCredential? CreateCredential()
    {
        if (string.IsNullOrWhiteSpace(_options.ProjectId) ||
            string.IsNullOrWhiteSpace(_options.ServiceAccountPath) ||
            !File.Exists(_options.ServiceAccountPath)) return null;
        return CredentialFactory.FromFile<ServiceAccountCredential>(_options.ServiceAccountPath)
            .ToGoogleCredential()
            .CreateScoped(MessagingScope);
    }
}
