using Microsoft.Extensions.Logging;
using SOS.BLL.DTOs.Credibility;
using SOS.BLL.Policies.Credibility;
using SOS.BLL.Services.Interfaces;
using SOS.Shared.Constants;

namespace SOS.BLL.Services.Implementations;

public sealed class CredibilityLevelChangeService(
    ICredibilitySupportNotifier notifier,
    ILogger<CredibilityLevelChangeService>? logger = null)
    : ICredibilityLevelChangeService
{
    public async Task<CredibilityLevelChangeDto?> NotifyIfLevelChangedAsync(
        Guid userId,
        int previousScore,
        int newScore,
        CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty)
            throw new ArgumentException("User ID is required.", nameof(userId));

        var previousLevel = CredibilityLevels.GetLevel(previousScore);
        var newLevel = CredibilityLevels.GetLevel(newScore);
        if (previousLevel == newLevel) return null;

        var change = new CredibilityLevelChangeDto(
            previousScore,
            newScore,
            previousLevel,
            newLevel);
        try
        {
            await notifier.NotifyCredibilityLevelChangedAsync(
                userId,
                previousScore,
                newScore,
                previousLevel.ToString(),
                newLevel.ToString(),
                cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger?.LogError(
                exception,
                "Notification {NotificationType} for user {UserId} could not be queued.",
                NotificationConstants.CredibilityAccessChangedType,
                userId);
        }

        return change;
    }
}
