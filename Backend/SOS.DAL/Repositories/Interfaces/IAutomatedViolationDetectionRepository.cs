using SOS.DAL.Repositories.Models;

namespace SOS.DAL.Repositories.Interfaces;

public interface IAutomatedViolationDetectionRepository
{
    Task<int> CountSosRequestsAsync(
        Guid requesterUserId,
        DateTime fromInclusive,
        DateTime toInclusive,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<UnconfirmedSosCandidate>> GetUnconfirmedSosCandidatesAsync(
        DateTime completedFromInclusive,
        DateTime completedToInclusive,
        int limit,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AbandonedRescueCandidate>> GetAbandonedRescueCandidatesAsync(
        DateTime closedFromInclusive,
        DateTime closedToInclusive,
        int limit,
        CancellationToken cancellationToken = default);
}
