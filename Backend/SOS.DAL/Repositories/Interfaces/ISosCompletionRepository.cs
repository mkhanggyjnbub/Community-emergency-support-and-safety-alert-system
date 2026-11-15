using SOS.DAL.Repositories.Models;

namespace SOS.DAL.Repositories.Interfaces;

public interface ISosCompletionRepository
{
    Task<SosCompletionStartResult> StartAsync(
        Guid rescueRequestId,
        Guid supporterUserId,
        string completionImageUrl,
        DateTime startedAt,
        DateTime expiresAt,
        CancellationToken cancellationToken = default);

    Task<SosCompletionDecisionResult> DecideAsync(
        Guid sosRequestId,
        Guid requesterUserId,
        bool needsMoreSupport,
        string? reason,
        string? description,
        string? evidenceUrl,
        DateTime decidedAt,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<SosCompletionDecisionResult>> CloseExpiredAsync(
        DateTime utcNow,
        int batchSize,
        CancellationToken cancellationToken = default);
}
