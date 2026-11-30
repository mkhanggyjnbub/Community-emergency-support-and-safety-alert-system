using Microsoft.EntityFrameworkCore;
using Npgsql;
using SOS.DAL.Database;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Interfaces;

namespace SOS.DAL.Repositories.Implementations;

public sealed class SosRequestRepository : GenericRepository<SosRequest>, ISosRequestRepository
{
    public SosRequestRepository(SosDbContext dbContext)
        : base(dbContext)
    {
    }

    public async Task<IReadOnlyList<SosRequest>> GetActiveAsync(
        CancellationToken cancellationToken = default) =>
        await Entities
            .AsNoTracking()
            .Include(request => request.RequesterUser)
            .Include(request => request.RescueRequests)
            .Where(request => request.Status == "pending" || request.Status == "active" ||
                request.Status == "pending_confirmation")
            .OrderByDescending(request => request.TriggeredAt)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<SosRequest>> GetActiveMapCandidatesAsync(
        Guid actorId,
        bool includeOwnRequests,
        bool includeAssignedSupporterRequests,
        IReadOnlyCollection<Guid> safetyCircleRequesterIds,
        CancellationToken cancellationToken = default)
    {
        var participantIds = safetyCircleRequesterIds.ToArray();
        return await Entities
            .AsNoTracking()
            .Include(request => request.RequesterUser)
            .Include(request => request.RescueRequests)
            .Where(request => request.Status == "pending" || request.Status == "active" ||
                request.Status == "pending_confirmation")
            .Where(request =>
                (includeOwnRequests && request.RequesterUserId == actorId) ||
                participantIds.Contains(request.RequesterUserId) ||
                (includeAssignedSupporterRequests && request.RescueRequests.Any(rescue =>
                    rescue.SupporterUserId == actorId &&
                    (rescue.Status == "accepted" || rescue.Status == "en_route" ||
                        rescue.Status == "arrived" || rescue.Status == "reserved"))))
            .OrderByDescending(request => request.TriggeredAt)
            .ToListAsync(cancellationToken);
    }

    public Task<SosRequest?> GetActiveMapRequestAsync(
        Guid sosRequestId,
        CancellationToken cancellationToken = default) =>
        Entities
            .AsNoTracking()
            .Include(request => request.RequesterUser)
            .Include(request => request.RescueRequests)
            .SingleOrDefaultAsync(request =>
                request.SosRequestId == sosRequestId &&
                (request.Status == "pending" || request.Status == "active" ||
                    request.Status == "pending_confirmation"),
                cancellationToken);

    public async Task<IReadOnlyList<SosRequest>> GetMonitoringAsync(
        CancellationToken cancellationToken = default) =>
        await Entities
            .AsNoTracking()
            .Include(request => request.RequesterUser)
            .Include(request => request.RescueRequests)
            .Where(request => request.Status == "pending" || request.Status == "active" ||
                request.Status == "pending_confirmation" || request.Status == "resolved" ||
                request.Status == "completed" || request.Status == "closed" ||
                request.Status == "cancelled")
            .OrderByDescending(request => request.TriggeredAt)
            .ToListAsync(cancellationToken);

    public Task<SosRequest?> GetByRequestIdAsync(
        Guid sosRequestId,
        CancellationToken cancellationToken = default)
    {
        return Entities
            .AsNoTracking()
            .Include(request => request.RescueRequests)
            .SingleOrDefaultAsync(
                request => request.SosRequestId == sosRequestId,
                cancellationToken);
    }

    public Task<SosRequest?> GetTrackingAsync(
        Guid sosRequestId,
        CancellationToken cancellationToken = default) =>
        Entities.AsNoTracking()
            .Include(request => request.RequesterUser)
            .Include(request => request.AdditionalRescueRequests)
            .Include(request => request.CompletionConfirmations)
            .Include(request => request.RescueRequests)
                .ThenInclude(rescue => rescue.SupporterUser)
            .SingleOrDefaultAsync(
                request => request.SosRequestId == sosRequestId,
                cancellationToken);

    public async Task<IReadOnlyList<AdditionalRescueRequest>> GetAdditionalRescueRequestsAsync(
        int limit,
        CancellationToken cancellationToken = default)
    {
        if (limit is < 1 or > 100) throw new ArgumentOutOfRangeException(nameof(limit));
        return await DbContext.AdditionalRescueRequests
            .AsNoTracking()
            .Include(request => request.SosRequest)
            .Include(request => request.RequestingSupporterUser)
            .OrderByDescending(request => request.CreatedAt)
            .ThenByDescending(request => request.AdditionalRescueRequestId)
            .Take(limit)
            .ToListAsync(cancellationToken);
    }

    public Task<SosRequest?> GetForUpdateAsync(
        Guid sosRequestId,
        CancellationToken cancellationToken = default) =>
        Entities.SingleOrDefaultAsync(
            request => request.SosRequestId == sosRequestId,
            cancellationToken);

    public async Task<bool> TryUpdateLocationAsync(
        Guid sosRequestId,
        Guid requesterUserId,
        NetTopologySuite.Geometries.Point location,
        decimal? accuracyM,
        DateTime capturedAt,
        CancellationToken cancellationToken = default)
    {
        // Keep the status/timestamp check in the update so concurrent close or GPS
        // requests cannot revive an SOS or overwrite a newer sample.
        var updated = await Entities
            .Where(request => request.SosRequestId == sosRequestId &&
                request.RequesterUserId == requesterUserId &&
                (request.Status == "pending" || request.Status == "active" ||
                    request.Status == "pending_confirmation") &&
                (request.LastLocationCapturedAt ?? request.LocationCapturedAt) < capturedAt)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(request => request.LastLocation, location)
                .SetProperty(request => request.LastLocationCapturedAt, capturedAt)
                .SetProperty(request => request.LocationAccuracyM, accuracyM), cancellationToken);
        return updated > 0;
    }

    public async Task<(SosRequest Entity, bool Created)> AddIdempotentAsync(
        SosRequest entity,
        CancellationToken cancellationToken = default)
    {
        var existing = await GetByRequestIdAsync(
            entity.SosRequestId,
            cancellationToken);
        if (existing is not null)
        {
            return (existing, false);
        }

        await Entities.AddAsync(entity, cancellationToken);
        try
        {
            await DbContext.SaveChangesAsync(cancellationToken);
            return (entity, true);
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is PostgresException
            {
                SqlState: PostgresErrorCodes.UniqueViolation,
                ConstraintName: "sos_request_pkey"
            })
        {
            DbContext.Entry(entity).State = EntityState.Detached;
            existing = await GetByRequestIdAsync(
                entity.SosRequestId,
                cancellationToken);
            if (existing is null)
            {
                throw;
            }

            return (existing, false);
        }
    }

}
