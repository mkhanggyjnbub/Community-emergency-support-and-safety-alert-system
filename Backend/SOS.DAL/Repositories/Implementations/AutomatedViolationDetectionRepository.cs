using Microsoft.EntityFrameworkCore;
using SOS.DAL.Database;
using SOS.DAL.Repositories.Interfaces;
using SOS.DAL.Repositories.Models;

namespace SOS.DAL.Repositories.Implementations;

public sealed class AutomatedViolationDetectionRepository(
    SosDbContext dbContext) : IAutomatedViolationDetectionRepository
{
    public Task<int> CountSosRequestsAsync(
        Guid requesterUserId,
        DateTime fromInclusive,
        DateTime toInclusive,
        CancellationToken cancellationToken = default) =>
        dbContext.SosRequests
            .AsNoTracking()
            .CountAsync(request =>
                    request.RequesterUserId == requesterUserId &&
                    request.TriggeredAt >= fromInclusive &&
                    request.TriggeredAt <= toInclusive,
                cancellationToken);

    public async Task<IReadOnlyList<UnconfirmedSosCandidate>> GetUnconfirmedSosCandidatesAsync(
        DateTime completedFromInclusive,
        DateTime completedToInclusive,
        int limit,
        CancellationToken cancellationToken = default)
    {
        var candidates = await dbContext.SosRequests
            .AsNoTracking()
            .Where(request => request.Status != "resolved")
            .SelectMany(
                request => request.RescueRequests
                    .Where(rescue => rescue.Status == "completed" &&
                                     rescue.CompletedAt >= completedFromInclusive &&
                                     rescue.CompletedAt <= completedToInclusive),
                (request, rescue) => new
                {
                    request.SosRequestId,
                    request.RequesterUserId,
                    RescueCompletedAt = rescue.CompletedAt!.Value
                })
            .GroupBy(candidate => new { candidate.SosRequestId, candidate.RequesterUserId })
            .Select(group => new
            {
                group.Key.SosRequestId,
                group.Key.RequesterUserId,
                RescueCompletedAt = group.Max(candidate => candidate.RescueCompletedAt)
            })
            .OrderBy(candidate => candidate.RescueCompletedAt)
            .Take(limit)
            .ToListAsync(cancellationToken);

        return candidates
            .Select(candidate => new UnconfirmedSosCandidate(
                candidate.SosRequestId,
                candidate.RequesterUserId,
                candidate.RescueCompletedAt))
            .ToArray();
    }

    public async Task<IReadOnlyList<AbandonedRescueCandidate>> GetAbandonedRescueCandidatesAsync(
        DateTime closedFromInclusive,
        DateTime closedToInclusive,
        int limit,
        CancellationToken cancellationToken = default) =>
        await dbContext.RescueRequests
            .AsNoTracking()
            .Where(rescue =>
                (rescue.Status == "accepted" ||
                 rescue.Status == "en_route" ||
                 rescue.Status == "arrived") &&
                rescue.SosRequest.Status == "resolved" &&
                rescue.SosRequest.ClosedAt >= closedFromInclusive &&
                rescue.SosRequest.ClosedAt <= closedToInclusive)
            .OrderBy(rescue => rescue.SosRequest.ClosedAt)
            .Take(limit)
            .Select(rescue => new AbandonedRescueCandidate(
                rescue.RescueRequestId,
                rescue.SupporterUserId,
                rescue.Status,
                rescue.SosRequest.ClosedAt!.Value))
            .ToListAsync(cancellationToken);
}
