using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;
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

    public async Task<SafetyCircle?> GetOrCreateOverviewByOwnerAsync(
        Guid ownerUserId,
        CancellationToken cancellationToken = default)
    {
        var circle = await GetOverviewByOwnerAsync(ownerUserId, cancellationToken);
        if (circle is not null) return circle;

        await using var transaction = await DbContext.Database.BeginTransactionAsync(cancellationToken);

        // Lock the owner so simultaneous first visits cannot create two circles.
        var owners = await DbContext.AppUsers
            .FromSqlInterpolated($"SELECT * FROM app_user WHERE app_user_id = {ownerUserId} FOR UPDATE")
            .AsNoTracking()
            .ToListAsync(cancellationToken);
        if (owners.Count == 0) return null;

        circle = await GetOverviewByOwnerAsync(ownerUserId, cancellationToken);
        if (circle is null)
        {
            await DbContext.SafetyCircles.AddAsync(new SafetyCircle
            {
                CircleId = Guid.CreateVersion7(),
                OwnerUserId = ownerUserId,
                CircleName = "My Safety Circle",
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            }, cancellationToken);
            await DbContext.SaveChangesAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return circle ?? await GetOverviewByOwnerAsync(ownerUserId, cancellationToken);
    }

    public async Task<IReadOnlyList<SafetyCircleMember>> GetMembershipsByUserAsync(
        Guid memberUserId,
        CancellationToken cancellationToken = default)
    {
        return await Entities
            .AsNoTrackingWithIdentityResolution()
            .AsSplitQuery()
            .Where(member => member.MemberUserId == memberUserId &&
                member.Circle.OwnerUserId != memberUserId &&
                (member.Status == "accepted" || member.Status == "invited"))
            .Include(member => member.Circle)
                .ThenInclude(circle => circle.OwnerUser)
            .Include(member => member.Circle)
                .ThenInclude(circle => circle.SafetyCircleMembers
                    .Where(other => other.Status == "accepted"))
                .ThenInclude(other => other.MemberUser)
            .OrderByDescending(member => member.JoinedAt ?? member.InvitedAt)
            .ToListAsync(cancellationToken);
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

    public async Task<IReadOnlySet<Guid>> GetAcceptedParticipantUserIdsAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var circleIds = DbContext.SafetyCircles
            .Where(circle => circle.OwnerUserId == userId ||
                circle.SafetyCircleMembers.Any(member =>
                    member.MemberUserId == userId && member.Status == "accepted"))
            .Select(circle => circle.CircleId);

        var ownerIds = DbContext.SafetyCircles
            .Where(circle => circleIds.Contains(circle.CircleId))
            .Select(circle => circle.OwnerUserId);
        var memberIds = Entities
            .Where(member => circleIds.Contains(member.CircleId) &&
                member.Status == "accepted")
            .Select(member => member.MemberUserId);

        return (await ownerIds
                .Concat(memberIds)
                .Distinct()
                .ToListAsync(cancellationToken))
            .ToHashSet();
    }

    public Task<SafetyCircleMember?> GetMemberAsync(
        Guid ownerUserId,
        Guid memberId,
        CancellationToken cancellationToken = default)
    {
        return Entities
            .Include(member => member.MemberUser)
            .Include(member => member.Circle)
                .ThenInclude(circle => circle.OwnerUser)
            .FirstOrDefaultAsync(member =>
                member.CircleMemberId == memberId &&
                member.Circle.OwnerUserId == ownerUserId &&
                member.Status == "accepted",
                cancellationToken);
    }

    public async Task<AppUser?> GetActiveUserByConnectionCodeAsync(
        string connectionCode, CancellationToken cancellationToken = default)
    {
        var activeUsers = DbContext.AppUsers.AsNoTracking()
            .Where(user => user.Status == "active");
        var exactMatch = await activeUsers.FirstOrDefaultAsync(
            user => user.ConnectionCode == connectionCode, cancellationToken);
        if (exactMatch is not null) return exactMatch;

        // Profile codes can be entered with any letter case; prefer the exact code when it exists.
        // Escape LIKE metacharacters so a code containing '_' remains an exact code lookup.
        var pattern = connectionCode.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");
        return await activeUsers.FirstOrDefaultAsync(
            user => EF.Functions.ILike(user.ConnectionCode, pattern, "\\"), cancellationToken);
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

    public Task<SafetyCircle?> GetCircleWithParticipantsAsync(
        Guid circleId, CancellationToken cancellationToken = default)
    {
        return DbContext.SafetyCircles.AsNoTracking().AsSplitQuery()
            .Include(circle => circle.OwnerUser)
            .Include(circle => circle.SafetyCircleMembers.Where(member => member.Status == "accepted"))
                .ThenInclude(member => member.MemberUser)
            .FirstOrDefaultAsync(circle => circle.CircleId == circleId, cancellationToken);
    }


    public async Task<ISafetyCircleJoinTransaction?> BeginJoinRequestAsync(
        Guid circleId,
        CancellationToken cancellationToken = default)
    {
        var transaction = await DbContext.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            // Serialize joins for this circle before reading its membership or capacity.
            var circles = await DbContext.SafetyCircles
                .FromSqlInterpolated($"SELECT * FROM safety_circle WHERE circle_id = {circleId} FOR UPDATE")
                .AsNoTracking()
                .ToListAsync(cancellationToken);
            if (circles.Count == 0)
            {
                await transaction.DisposeAsync();
                return null;
            }

            return new SafetyCircleJoinTransaction(transaction);
        }
        catch
        {
            await transaction.DisposeAsync();
            throw;
        }
    }

    public async Task SaveJoinRequestAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            await DbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is PostgresException
            {
                SqlState: PostgresErrorCodes.UniqueViolation,
                ConstraintName: "safety_circle_member_circle_id_member_user_id_key"
            })
        {
            throw new InvalidOperationException(
                "You already belong to this circle or have a pending request.", exception);
        }
    }

    private sealed class SafetyCircleJoinTransaction(IDbContextTransaction transaction)
        : ISafetyCircleJoinTransaction
    {
        public Task CommitAsync(CancellationToken cancellationToken = default) =>
            transaction.CommitAsync(cancellationToken);

        public ValueTask DisposeAsync() => transaction.DisposeAsync();
    }

    public Task<SafetyCircleMember?> GetPendingRequestAsync(
        Guid ownerUserId,
        Guid memberId,
        CancellationToken cancellationToken = default)
    {
        return Entities
            .Include(member => member.MemberUser)
            .Include(member => member.Circle)
            .FirstOrDefaultAsync(member =>
            member.CircleMemberId == memberId &&
            member.Circle.OwnerUserId == ownerUserId &&
            member.Status == "invited",
            cancellationToken);
    }
}
