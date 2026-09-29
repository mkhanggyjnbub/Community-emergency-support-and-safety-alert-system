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

    public Task<SafetyCircle?> GetOverviewByOwnerAsync(
        Guid ownerUserId,
        CancellationToken cancellationToken = default)
    {
        return DbContext.SafetyCircles
            .AsNoTracking()
            .AsSplitQuery()
            .Include(circle => circle.OwnerUser)
            .Include(circle => circle.SafetyCircleMembers
                .Where(member => member.Status == "accepted" || member.Status == "invited"))
            .ThenInclude(member => member.MemberUser)
            .FirstOrDefaultAsync(circle => circle.OwnerUserId == ownerUserId, cancellationToken);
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

    public Task<SafetyCircle?> GetCircleByConnectionCodeAsync(
        string connectionCode,
        CancellationToken cancellationToken = default)
    {
        return DbContext.SafetyCircles
            .AsNoTracking()
            .Include(circle => circle.OwnerUser)
            .FirstOrDefaultAsync(circle => circle.OwnerUser.ConnectionCode == connectionCode, cancellationToken);
    }

    public Task<SafetyCircleMember?> GetMemberByCircleAndUserAsync(
        Guid circleId,
        Guid memberUserId,
        CancellationToken cancellationToken = default)
    {
        return Entities.FirstOrDefaultAsync(member =>
            member.CircleId == circleId && member.MemberUserId == memberUserId,
            cancellationToken);
    }

    public Task<SafetyCircleMember?> GetPendingRequestAsync(
        Guid ownerUserId,
        Guid memberId,
        CancellationToken cancellationToken = default)
    {
        return Entities.FirstOrDefaultAsync(member =>
            member.CircleMemberId == memberId &&
            member.Circle.OwnerUserId == ownerUserId &&
            member.Status == "invited",
            cancellationToken);
    }
}
