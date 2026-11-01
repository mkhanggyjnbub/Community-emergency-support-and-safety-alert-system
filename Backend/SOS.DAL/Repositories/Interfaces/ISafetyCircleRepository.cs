using SOS.DAL.Entities;

namespace SOS.DAL.Repositories.Interfaces;

public interface ISafetyCircleRepository : IGenericRepository<SafetyCircleMember>
{
    Task<SafetyCircle?> GetOverviewByOwnerAsync(
        Guid ownerUserId,
        CancellationToken cancellationToken = default);

    Task<SafetyCircle?> GetOrCreateOverviewByOwnerAsync(
        Guid ownerUserId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<SafetyCircleMember>> GetMembershipsByUserAsync(
        Guid memberUserId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<SafetyCircleMember>> GetMembersByOwnerAsync(
        Guid ownerUserId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlySet<Guid>> GetAcceptedParticipantUserIdsAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<SafetyCircleMember?> GetMemberAsync(
        Guid ownerUserId,
        Guid memberId,
        CancellationToken cancellationToken = default);

    Task<AppUser?> GetActiveUserByConnectionCodeAsync(
        string connectionCode,
        CancellationToken cancellationToken = default);

    Task<ISafetyCircleJoinTransaction?> BeginJoinRequestAsync(
        Guid circleId,
        CancellationToken cancellationToken = default);

    Task SaveJoinRequestAsync(CancellationToken cancellationToken = default);

    Task<SafetyCircleMember?> GetMemberByCircleAndUserAsync(
        Guid circleId,
        Guid memberUserId,
        CancellationToken cancellationToken = default);

    Task<SafetyCircle?> GetCircleWithParticipantsAsync(
        Guid circleId,
        CancellationToken cancellationToken = default);


    Task<SafetyCircleMember?> GetPendingRequestAsync(
        Guid ownerUserId,
        Guid memberId,
        CancellationToken cancellationToken = default);
}
