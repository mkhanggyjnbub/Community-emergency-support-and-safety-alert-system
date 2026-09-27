using Microsoft.EntityFrameworkCore;
using SOS.DAL.Database;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Interfaces;

namespace SOS.DAL.Repositories.Implementations;

public sealed class SafetyCircleRepository : GenericRepository<SafetyCircleMember>, ISafetyCircleRepository
{
    public SafetyCircleRepository(SosDbContext dbContext)
        : base(dbContext)
    {
    }

    public async Task<IReadOnlyList<SafetyCircleMember>> GetMembersByOwnerAsync(
        Guid ownerUserId,
        CancellationToken cancellationToken = default)
    {
        return await Entities
            .AsNoTracking()
            .Include(member => member.MemberUser)
            .Where(member =>
                member.Circle.OwnerUserId == ownerUserId &&
                (member.Status == "accepted" || member.Status == "invited"))
            .ToListAsync(cancellationToken);
    }

    public Task<SafetyCircleMember?> GetMemberAsync(
        Guid ownerUserId,
        Guid memberId,
        CancellationToken cancellationToken = default)
    {
        return Entities
            .Include(member => member.MemberUser)
            .FirstOrDefaultAsync(member =>
                member.CircleMemberId == memberId &&
                member.Circle.OwnerUserId == ownerUserId &&
                member.Status == "accepted",
                cancellationToken);
    }
}
