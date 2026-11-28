using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NetTopologySuite.Geometries;
using SOS.DAL.Database;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Interfaces;
using SOS.DAL.Repositories.Models;

namespace SOS.DAL.Repositories.Implementations;

public sealed class DangerousRouteRepository : IDangerousRouteRepository
{
    private const string ChangeRequestSchema = "dangerous-route-change-v1";
    private readonly SosDbContext _dbContext;

    public DangerousRouteRepository(SosDbContext dbContext) => _dbContext = dbContext;

    public async Task<IReadOnlyList<DangerousRouteData>> GetVisibleAsync(
        bool includeUnapproved,
        CancellationToken cancellationToken = default)
    {
        var query = BaseQuery();
        if (!includeUnapproved)
            query = query.Where(item => item.Status == "approved"
                && item.Visibility == "public"
                && (item.ExpiresAt == null || item.ExpiresAt > DateTime.UtcNow));
        var routes = await query.OrderByDescending(item => item.CreatedAt).ToListAsync(cancellationToken);
        return routes.Select(route => ToData(route)).ToArray();
    }

    public async Task<DangerousRouteData?> GetDetailAsync(
        Guid routeId,
        bool includeUnapproved,
        CancellationToken cancellationToken = default)
    {
        var route = await BaseQuery().FirstOrDefaultAsync(
            item => item.RouteId == routeId && (includeUnapproved
                || (item.Status == "approved"
                    && item.Visibility == "public"
                    && (item.ExpiresAt == null || item.ExpiresAt > DateTime.UtcNow))),
            cancellationToken);
        return route is null ? null : ToData(route);
    }

    public async Task<IReadOnlyList<DangerousRouteData>> GetOwnedByUserAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var routes = await BaseQuery()
            .Where(item => item.CreatedByAppUserId == userId)
            .OrderByDescending(item => item.CreatedAt)
            .ToListAsync(cancellationToken);
        return routes.Select(route => ToData(route)).ToArray();
    }

    public async Task<DangerousRouteData> CreateAsync(
        CreateDangerousRouteData route,
        CancellationToken cancellationToken = default)
    {
        var entity = new DangerousRoute
        {
            RouteId = route.RouteId,
            RouteName = route.RouteName,
            Description = route.Description,
            PathGeometry = CreateLine(route.PathCoordinates),
            RiskLevel = route.RiskLevel,
            Status = route.Status,
            Visibility = route.Visibility,
            ExpiresAt = route.ExpiresAt,
            CreatedByAppUserId = route.CreatedByAppUserId,
            CreatedByStaffId = route.CreatedByStaffId,
            ReviewedByStaffId = route.ReviewedByStaffId,
            ImageFileName = route.ImageFileName,
            ImageOwnerId = route.ImageOwnerId,
            CreatedAt = route.CreatedAt,
            UpdatedAt = route.UpdatedAt
        };
        await _dbContext.DangerousRoutes.AddAsync(entity, cancellationToken);
        await _dbContext.SaveChangesAsync(cancellationToken);
        return ToData(entity);
    }

    public async Task<DangerousRouteUpdateResult?> UpdateAsync(
        UpdateDangerousRouteData route,
        CancellationToken cancellationToken = default)
    {
        var entity = await _dbContext.DangerousRoutes
            .Include(item => item.CreatedByAppUser)
            .Include(item => item.CreatedByStaff)
            .Include(item => item.Reports)
            .FirstOrDefaultAsync(item => item.RouteId == route.RouteId, cancellationToken);
        if (entity is null) return null;
        var wasPublic = IsPublic(entity);
        var previousImageFileName = entity.ImageFileName;
        var previousImageOwnerId = entity.ImageOwnerId;
        entity.RouteName = route.RouteName;
        entity.Description = route.Description;
        entity.PathGeometry = CreateLine(route.PathCoordinates);
        entity.RiskLevel = route.RiskLevel;
        entity.Status = route.Status;
        entity.Visibility = route.Visibility;
        entity.ExpiresAt = route.ExpiresAt;
        entity.ReviewedByStaffId = route.ReviewedByStaffId;
        entity.UpdatedAt = route.UpdatedAt;
        if (route.ReplacementImageFileName is not null
            && route.ReplacementImageOwnerId is not null)
        {
            entity.ImageFileName = route.ReplacementImageFileName;
            entity.ImageOwnerId = route.ReplacementImageOwnerId;
        }
        await _dbContext.SaveChangesAsync(cancellationToken);
        return new DangerousRouteUpdateResult(
            ToData(entity),
            wasPublic,
            previousImageFileName,
            previousImageOwnerId);
    }

    public async Task<DangerousRouteDeleteResult?> DeleteAsync(
        Guid routeId,
        CancellationToken cancellationToken = default)
    {
        var entity = await _dbContext.DangerousRoutes.FirstOrDefaultAsync(
            item => item.RouteId == routeId,
            cancellationToken);
        if (entity is null) return null;
        var result = new DangerousRouteDeleteResult(
            IsPublic(entity),
            entity.ImageFileName,
            entity.ImageOwnerId);
        _dbContext.DangerousRoutes.Remove(entity);
        await _dbContext.SaveChangesAsync(cancellationToken);
        return result;
    }

    public async Task<DangerousRouteChangeRequestData?> GetPendingChangeRequestAsync(
        Guid routeId,
        CancellationToken cancellationToken = default)
    {
        var request = await ChangeRequestQuery().FirstOrDefaultAsync(
            item => item.RouteId == routeId && item.Status == "pending",
            cancellationToken);
        return request is null ? null : ToChangeRequestData(request);
    }

    public async Task<IReadOnlyList<DangerousRouteChangeRequestData>> GetPendingChangeRequestsAsync(
        CancellationToken cancellationToken = default)
    {
        var requests = await ChangeRequestQuery()
            .Where(item => item.Status == "pending")
            .OrderBy(item => item.CreatedAt)
            .ToListAsync(cancellationToken);
        return requests.Select(ToChangeRequestData).ToArray();
    }

    public async Task<DangerousRouteChangeRequestData> CreateChangeRequestAsync(
        CreateDangerousRouteChangeRequestData request,
        CancellationToken cancellationToken = default)
    {
        var payload = new DangerousRouteChangePayload(
            ChangeRequestSchema,
            request.RequestType,
            request.ProposedRouteName,
            request.ProposedDescription,
            request.ProposedStartLatitude,
            request.ProposedStartLongitude,
            request.ProposedEndLatitude,
            request.ProposedEndLongitude,
            request.ProposedPathCoordinates,
            request.ProposedRiskLevel,
            request.ProposedExpiresAt,
            request.ProposedVisibility);
        var entity = new Report
        {
            ReportId = request.ChangeRequestId,
            ReporterUserId = request.RequestedByAppUserId,
            RouteId = request.RouteId,
            Reason = JsonSerializer.Serialize(payload),
            Status = "pending",
            CreatedAt = request.CreatedAt
        };
        await _dbContext.Reports.AddAsync(entity, cancellationToken);
        await _dbContext.SaveChangesAsync(cancellationToken);
        var created = await ChangeRequestQuery().FirstAsync(
            item => item.ReportId == request.ChangeRequestId,
            cancellationToken);
        return ToChangeRequestData(created);
    }

    public async Task<DangerousRouteChangeReviewResult?> ReviewChangeRequestAsync(
        Guid changeRequestId,
        Guid reviewerStaffId,
        bool approved,
        string? reviewNote,
        DateTime reviewedAt,
        CancellationToken cancellationToken = default)
    {
        await using var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);
        var request = await _dbContext.Reports
            .Include(item => item.ReporterUser)
            .Include(item => item.Route).ThenInclude(item => item!.CreatedByAppUser)
            .Include(item => item.Route).ThenInclude(item => item!.CreatedByStaff)
            .Include(item => item.Route).ThenInclude(item => item!.Reports)
            .FirstOrDefaultAsync(
                item => item.ReportId == changeRequestId
                    && item.Reason.StartsWith("{\"Schema\":\"dangerous-route-change-v1\""),
                cancellationToken);
        if (request is null) return null;
        if (request.Status != "pending")
            throw new InvalidOperationException("This dangerous route change request has already been reviewed.");

        var payload = ParsePayload(request.Reason);
        var route = request.Route
            ?? throw new InvalidOperationException("The dangerous route change request target is missing.");
        var wasPublic = IsPublic(route);
        if (approved && payload.RequestType == "update")
        {
            route.RouteName = payload.ProposedRouteName
                ?? throw new InvalidOperationException("The update request is incomplete.");
            route.Description = payload.ProposedDescription;
            route.PathGeometry = payload.ProposedPathCoordinates is { Count: >= 2 } path
                ? CreateLine(path)
                : throw new InvalidOperationException("The update request path is missing.");
            route.RiskLevel = payload.ProposedRiskLevel
                ?? throw new InvalidOperationException("The update request risk level is missing.");
            route.ExpiresAt = payload.ProposedExpiresAt;
            route.Visibility = payload.ProposedVisibility ?? route.Visibility;
            route.ReviewedByStaffId = reviewerStaffId;
            route.UpdatedAt = reviewedAt;
        }
        else if (approved && payload.RequestType == "delete")
        {
            route.Status = "archived";
            route.ReviewedByStaffId = reviewerStaffId;
            route.UpdatedAt = reviewedAt;
        }

        request.Status = approved ? "valid" : "invalid";
        request.ReviewedByStaffId = reviewerStaffId;
        request.ReviewNote = reviewNote;
        request.ReviewedAt = reviewedAt;
        await _dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new DangerousRouteChangeReviewResult(
            ToChangeRequestData(request),
            ToData(route),
            wasPublic);
    }

    private IQueryable<DangerousRoute> BaseQuery() => _dbContext.DangerousRoutes
        .AsNoTracking()
        .Include(item => item.CreatedByAppUser)
        .Include(item => item.CreatedByStaff)
        .Include(item => item.Reports);

    private IQueryable<Report> ChangeRequestQuery() => _dbContext.Reports
        .AsNoTracking()
        .Where(item => item.RouteId != null
            && item.Reason.StartsWith("{\"Schema\":\"dangerous-route-change-v1\""))
        .Include(item => item.ReporterUser)
        .Include(item => item.Route).ThenInclude(item => item!.CreatedByAppUser)
        .Include(item => item.Route).ThenInclude(item => item!.CreatedByStaff);

    private static DangerousRouteData ToData(
        DangerousRoute route,
        string? pendingChangeTypeOverride = null,
        string? pendingChangeStatusOverride = null)
    {
        var coordinates = route.PathGeometry.Coordinates;
        if (coordinates.Length < 2)
            throw new InvalidOperationException("Dangerous route path must contain two points.");
        var pending = route.Reports.FirstOrDefault(item =>
            item.Status == "pending" && TryParsePayload(item.Reason, out _));
        var pendingPayload = pending is null ? null : ParsePayload(pending.Reason);
        return new DangerousRouteData(
            route.RouteId,
            route.RouteName,
            route.Description,
            coordinates[0].Y,
            coordinates[0].X,
            coordinates[^1].Y,
            coordinates[^1].X,
            coordinates.Select(point => new DangerousRoutePointData(point.Y, point.X)).ToArray(),
            route.RiskLevel,
            route.Status,
            route.CreatedByAppUserId,
            route.CreatedByStaffId,
            route.ReviewedByStaffId,
            route.ImageFileName,
            route.ImageOwnerId,
            route.CreatedByAppUser?.FullName ?? route.CreatedByStaff?.FullName,
            pendingChangeTypeOverride ?? pendingPayload?.RequestType,
            pendingChangeStatusOverride ?? pending?.Status,
            route.CreatedAt,
            route.UpdatedAt,
            route.ExpiresAt,
            route.Visibility)
        {
            CreatorAvatarUrl = route.CreatedByAppUser?.AvatarUrl ?? route.CreatedByStaff?.AvatarUrl,
            CreatorRole = route.CreatedByAppUser?.UserType ?? route.CreatedByStaff?.Position
        };
    }

    private static DangerousRouteChangeRequestData ToChangeRequestData(Report request)
    {
        var payload = ParsePayload(request.Reason);
        return new DangerousRouteChangeRequestData(
            request.ReportId,
            request.RouteId ?? throw new InvalidOperationException("Dangerous route target is missing."),
            request.ReporterUserId,
            request.ReporterUser.FullName,
            payload.RequestType,
            request.Status,
            payload.ProposedRouteName,
            payload.ProposedDescription,
            payload.ProposedStartLatitude,
            payload.ProposedStartLongitude,
            payload.ProposedEndLatitude,
            payload.ProposedEndLongitude,
            payload.ProposedPathCoordinates,
            payload.ProposedRiskLevel,
            request.ReviewNote,
            request.CreatedAt,
            request.ReviewedAt,
            ToData(
                request.Route ?? throw new InvalidOperationException("Dangerous route target is missing."),
                request.Status == "pending" ? payload.RequestType : null,
                request.Status == "pending" ? "pending" : null),
            payload.ProposedExpiresAt,
            payload.ProposedVisibility);
    }

    private static LineString CreateLine(IReadOnlyList<DangerousRoutePointData> path) =>
        new(path.Select(point => new Coordinate(point.Longitude, point.Latitude)).ToArray()) { SRID = 4326 };

    private static bool IsPublic(DangerousRoute route) =>
        string.Equals(route.Status, "approved", StringComparison.OrdinalIgnoreCase)
        && string.Equals(route.Visibility, "public", StringComparison.OrdinalIgnoreCase)
        && (route.ExpiresAt is null || route.ExpiresAt > DateTime.UtcNow);

    private static DangerousRouteChangePayload ParsePayload(string reason) =>
        JsonSerializer.Deserialize<DangerousRouteChangePayload>(reason)
        ?? throw new InvalidOperationException("Dangerous route change request payload is invalid.");

    private static bool TryParsePayload(string reason, out DangerousRouteChangePayload? payload)
    {
        payload = null;
        if (!reason.StartsWith("{\"Schema\":\"dangerous-route-change-v1\"", StringComparison.Ordinal)) return false;
        try
        {
            payload = ParsePayload(reason);
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private sealed record DangerousRouteChangePayload(
        string Schema,
        string RequestType,
        string? ProposedRouteName,
        string? ProposedDescription,
        double? ProposedStartLatitude,
        double? ProposedStartLongitude,
        double? ProposedEndLatitude,
        double? ProposedEndLongitude,
        IReadOnlyList<DangerousRoutePointData>? ProposedPathCoordinates,
        string? ProposedRiskLevel,
        DateTime? ProposedExpiresAt = null,
        string? ProposedVisibility = null);
}
