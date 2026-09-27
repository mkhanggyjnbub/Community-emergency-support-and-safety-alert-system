using SOS.DAL.Entities;

namespace SOS.DAL.Repositories.Interfaces;

public interface ISafetyCircleRepository : IGenericRepository<SafetyCircleMember>
{
    Task<IReadOnlyList<SafetyCircleMember>> GetMembersByOwnerAsync(
        Guid ownerUserId,
        CancellationToken cancellationToken = default);

    Task<SafetyCircleMember?> GetMemberAsync(
        Guid ownerUserId,
        Guid memberId,
        CancellationToken cancellationToken = default);
}
