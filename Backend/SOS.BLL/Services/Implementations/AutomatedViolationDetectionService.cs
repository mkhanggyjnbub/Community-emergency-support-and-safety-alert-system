using Microsoft.Extensions.Logging;
using SOS.BLL.Services.Interfaces;
using SOS.DAL.Repositories.Interfaces;

namespace SOS.BLL.Services.Implementations;

public sealed class AutomatedViolationDetectionService(
    IAutomatedViolationDetectionRepository repository,
    IViolationEnforcementService enforcement,
    ILogger<AutomatedViolationDetectionService> logger)
    : IAutomatedViolationDetectionService
{
    private const int SpamThreshold = 3;
    private const int CandidateBatchSize = 100;
    private static readonly TimeSpan SpamWindow = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan ConfirmationGrace = TimeSpan.FromHours(24);
    private static readonly TimeSpan AbandonmentGrace = TimeSpan.FromMinutes(30);
    private static readonly TimeSpan ScanLookback = TimeSpan.FromDays(7);

    public async Task EvaluateSosCreatedAsync(
        Guid requesterUserId,
        Guid sosRequestId,
        DateTime triggeredAt,
        CancellationToken cancellationToken = default)
    {
        if (requesterUserId == Guid.Empty || sosRequestId == Guid.Empty)
        {
            throw new ArgumentException("Requester and SOS request identifiers are required.");
        }

        var utcTriggeredAt = EnsureUtc(triggeredAt);
        var recentCount = await repository.CountSosRequestsAsync(
            requesterUserId,
            utcTriggeredAt - SpamWindow,
            utcTriggeredAt,
            cancellationToken);
        if (recentCount < SpamThreshold)
        {
            return;
        }

        await enforcement.ApplyAutomaticAsync(
            requesterUserId,
            "CUSTOMER_SPAM_SOS",
            $"System detected {recentCount} SOS requests within {SpamWindow.TotalMinutes:0} minutes; latest request: {sosRequestId}.",
            $"CUSTOMER_SPAM_SOS:{requesterUserId:N}:{utcTriggeredAt:yyyyMMdd}",
            cancellationToken);
    }

    public async Task ScanOverdueBehaviorAsync(
        DateTime utcNow,
        CancellationToken cancellationToken = default)
    {
        utcNow = EnsureUtc(utcNow);
        var from = utcNow - ScanLookback;

        var unconfirmed = await repository.GetUnconfirmedSosCandidatesAsync(
            from,
            utcNow - ConfirmationGrace,
            CandidateBatchSize,
            cancellationToken);
        foreach (var candidate in unconfirmed)
        {
            await ApplyCandidateAsync(
                candidate.RequesterUserId,
                "CUSTOMER_NO_CONFIRM",
                $"Rescue was completed at {candidate.RescueCompletedAt:O}, but SOS {candidate.SosRequestId} was not confirmed within 24 hours.",
                $"CUSTOMER_NO_CONFIRM:{candidate.SosRequestId:N}",
                cancellationToken);
        }

        var abandoned = await repository.GetAbandonedRescueCandidatesAsync(
            from,
            utcNow - AbandonmentGrace,
            CandidateBatchSize,
            cancellationToken);
        foreach (var candidate in abandoned)
        {
            await ApplyCandidateAsync(
                candidate.SupporterUserId,
                "SUPPORTER_ABANDON_MISSION",
                $"SOS closed at {candidate.SosClosedAt:O} while rescue assignment {candidate.RescueRequestId} remained '{candidate.Status}'.",
                $"SUPPORTER_ABANDON_MISSION:{candidate.RescueRequestId:N}",
                cancellationToken);
        }
    }

    private async Task ApplyCandidateAsync(
        Guid userId,
        string behaviorCode,
        string reason,
        string key,
        CancellationToken cancellationToken)
    {
        try
        {
            await enforcement.ApplyAutomaticAsync(
                userId,
                behaviorCode,
                reason,
                key,
                cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogError(
                exception,
                "Automatic violation detection failed for behavior {BehaviorCode}, user {UserId}, key {IdempotencyKey}.",
                behaviorCode,
                userId,
                key);
        }
    }

    private static DateTime EnsureUtc(DateTime value) => value.Kind switch
    {
        DateTimeKind.Utc => value,
        DateTimeKind.Local => value.ToUniversalTime(),
        _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
    };
}
