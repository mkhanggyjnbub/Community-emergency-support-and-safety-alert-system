using Microsoft.EntityFrameworkCore;
using NetTopologySuite.Geometries;
using SOS.DAL.Database;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Interfaces;
using SOS.DAL.Repositories.Models;

namespace SOS.DAL.Repositories.Implementations;

public sealed class DangerZoneRepository : IDangerZoneRepository
{
    private readonly SosDbContext _dbContext;

    public DangerZoneRepository(SosDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<IReadOnlyList<DangerZoneData>> GetVisibleAsync(
        bool includeUnapproved,
        CancellationToken cancellationToken = default)
    {
        var query = BaseQuery();
        if (!includeUnapproved)
            query = query.Where(zone => zone.Status == "approved"
                && (zone.ExpiresAt == null || zone.ExpiresAt > DateTime.UtcNow));
        var zones = await query.OrderByDescending(zone => zone.UpdatedAt).ToListAsync(cancellationToken);
        return zones.Select(ToData).ToArray();
    }

    public async Task<DangerZoneData?> GetDetailAsync(
        Guid zoneId,
        bool includeUnapproved,
        CancellationToken cancellationToken = default)
    {
        var zone = await BaseQuery().FirstOrDefaultAsync(
            item => item.ZoneId == zoneId && (includeUnapproved
                || (item.Status == "approved"
                    && (item.ExpiresAt == null || item.ExpiresAt > DateTime.UtcNow))),
            cancellationToken);
        return zone is null ? null : ToData(zone);
    }

    public async Task<DangerZoneData> CreateAsync(
        SaveDangerZoneData zone,
        CancellationToken cancellationToken = default)
    {
        var entity = new DangerZone
        {
            ZoneId = zone.ZoneId,
            ZoneName = zone.ZoneName,
            Description = zone.Description,
            CreatedType = "MANUAL",
            CreatedByStaffId = zone.CreatedByStaffId,
            BoundaryGeometry = CreatePolygon(zone.Boundary),
            RiskLevel = zone.RiskLevel,
            Status = zone.Status,
            ExpiresAt = zone.ExpiresAt,
            CreatedAt = zone.UpdatedAt,
            UpdatedAt = zone.UpdatedAt
        };
        await _dbContext.DangerZones.AddAsync(entity, cancellationToken);
        await _dbContext.SaveChangesAsync(cancellationToken);
        var created = await BaseQuery().SingleAsync(
            item => item.ZoneId == entity.ZoneId,
            cancellationToken);
        return ToData(created);
    }

    public async Task<DangerZoneData?> UpdateAsync(
        SaveDangerZoneData zone,
        CancellationToken cancellationToken = default)
    {
        var entity = await _dbContext.DangerZones
            .Include(item => item.CreatedByStaff)
            .FirstOrDefaultAsync(
            item => item.ZoneId == zone.ZoneId,
            cancellationToken);
        if (entity is null) return null;
        entity.ZoneName = zone.ZoneName;
        entity.Description = zone.Description;
        entity.BoundaryGeometry = CreatePolygon(zone.Boundary);
        entity.RiskLevel = zone.RiskLevel;
        entity.Status = zone.Status;
        entity.ExpiresAt = zone.ExpiresAt;
        entity.UpdatedAt = zone.UpdatedAt;
        await _dbContext.SaveChangesAsync(cancellationToken);
        return ToData(entity);
    }

    public async Task<bool> DeleteAsync(
        Guid zoneId,
        CancellationToken cancellationToken = default)
    {
        await using var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);
        var entity = await _dbContext.DangerZones.FirstOrDefaultAsync(
            item => item.ZoneId == zoneId,
            cancellationToken);
        if (entity is null) return false;

        await _dbContext.AiAnalysisResults
            .Where(item => item.ZoneId == zoneId)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(item => item.ZoneId, (Guid?)null),
                cancellationToken);
        await _dbContext.DangerZoneCheckpoints
            .Where(item => item.DangerZoneId == zoneId)
            .ExecuteDeleteAsync(cancellationToken);
        await _dbContext.Comments
            .Where(item => item.ZoneId == zoneId)
            .ExecuteDeleteAsync(cancellationToken);
        await _dbContext.Reports
            .Where(item => item.ZoneId == zoneId)
            .ExecuteDeleteAsync(cancellationToken);
        _dbContext.DangerZones.Remove(entity);
        await _dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    private IQueryable<DangerZone> BaseQuery() => _dbContext.DangerZones
        .AsNoTracking()
        .Include(item => item.CreatedByStaff);

    private static Polygon CreatePolygon(IReadOnlyList<DangerZonePointData> boundary)
    {
        var coordinates = boundary
            .Select(point => new Coordinate(point.Longitude, point.Latitude))
            .ToArray();
        var ring = new LinearRing(coordinates) { SRID = 4326 };
        return new Polygon(ring) { SRID = 4326 };
    }

    private static DangerZoneData ToData(DangerZone zone) => new(
        zone.ZoneId,
        zone.ZoneName,
        zone.Description,
        zone.BoundaryGeometry.ExteriorRing.Coordinates
            .Select(point => new DangerZonePointData(point.Y, point.X))
            .ToArray(),
        zone.RiskLevel,
        zone.Status,
        zone.CreatedByStaffId,
        zone.CreatedByStaff?.FullName,
        zone.CreatedAt,
        zone.UpdatedAt,
        zone.ExpiresAt)
    {
        CreatorAvatarUrl = zone.CreatedByStaff?.AvatarUrl,
        CreatorRole = zone.CreatedByStaff?.Position
    };
}
