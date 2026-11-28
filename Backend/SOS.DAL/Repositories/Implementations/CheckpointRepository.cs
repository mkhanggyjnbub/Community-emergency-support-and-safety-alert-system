using Microsoft.EntityFrameworkCore;
using NetTopologySuite.Geometries;
using System.Text.Json;
using SOS.DAL.Database;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Interfaces;
using SOS.DAL.Repositories.Models;

namespace SOS.DAL.Repositories.Implementations;

public sealed class CheckpointRepository : ICheckpointRepository
{
    private const string ChangeRequestSchema = "checkpoint-change-v1";
    private readonly SosDbContext _dbContext;

    public CheckpointRepository(SosDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<IReadOnlyList<CheckpointData>> GetVisibleAsync(
        bool includeUnapproved,
        CancellationToken cancellationToken = default)
    {
        var query = BaseQuery();
        if (!includeUnapproved)
            query = query.Where(item => item.Status == "approved"
                && item.Visibility == "public"
                && (item.ExpiresAt == null || item.ExpiresAt > DateTime.UtcNow));

        var checkpoints = await query
            .OrderByDescending(item => item.CreatedAt)
            .ToListAsync(cancellationToken);
        return checkpoints.Select(item => ToData(item)).ToArray();
    }

    public async Task<CheckpointData?> GetDetailAsync(
        Guid checkpointId,
        bool includeUnapproved,
        CancellationToken cancellationToken = default)
    {
        var checkpoint = await BaseQuery().FirstOrDefaultAsync(
            item => item.CheckpointId == checkpointId
                && (includeUnapproved || (item.Status == "approved"
                    && item.Visibility == "public"
                    && (item.ExpiresAt == null || item.ExpiresAt > DateTime.UtcNow))),
            cancellationToken);
        return checkpoint is null ? null : ToData(checkpoint);
    }

    public async Task<CheckpointData?> GetByClientRequestIdAsync(
        Guid clientRequestId,
        CancellationToken cancellationToken = default)
    {
        var checkpoint = await BaseQuery().FirstOrDefaultAsync(
            item => item.ClientRequestId == clientRequestId,
            cancellationToken);
        return checkpoint is null ? null : ToData(checkpoint);
    }

    public async Task<IReadOnlyList<CheckpointData>> GetOwnedByUserAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var checkpoints = await BaseQuery()
            .Where(item => item.CreatedByAppUserId == userId)
            .OrderByDescending(item => item.CreatedAt)
            .ToListAsync(cancellationToken);
        return checkpoints.Select(item => ToData(item)).ToArray();
    }

    public async Task<CheckpointData> CreateAsync(
        CreateCheckpointData checkpoint,
        CancellationToken cancellationToken = default)
    {
        var entity = new Checkpoint
        {
            CheckpointId = checkpoint.CheckpointId,
            ClientRequestId = checkpoint.ClientRequestId,
            CheckpointName = checkpoint.CheckpointName,
            Description = checkpoint.Description,
            Location = CreatePoint(checkpoint.Longitude, checkpoint.Latitude),
            RiskLevel = checkpoint.RiskLevel,
            Status = checkpoint.Status,
            Visibility = checkpoint.Visibility,
            ImageFileName = checkpoint.ImageFileName,
            ImageOwnerId = checkpoint.ImageOwnerId,
            CreatedByAppUserId = checkpoint.CreatedByAppUserId,
            CreatedByStaffId = checkpoint.CreatedByStaffId,
            ReviewedByStaffId = checkpoint.ReviewedByStaffId,
            CreatedAt = checkpoint.CreatedAt,
            UpdatedAt = checkpoint.UpdatedAt,
            ExpiresAt = checkpoint.ExpiresAt
        };

        await _dbContext.Checkpoints.AddAsync(entity, cancellationToken);
        await _dbContext.SaveChangesAsync(cancellationToken);
        return ToData(entity);
    }

    public async Task<CheckpointUpdateResult?> UpdateAsync(
        UpdateCheckpointData checkpoint,
        CancellationToken cancellationToken = default)
    {
        var entity = await _dbContext.Checkpoints
            .Include(item => item.CreatedByAppUser)
            .Include(item => item.CreatedByStaff)
            .FirstOrDefaultAsync(item => item.CheckpointId == checkpoint.CheckpointId, cancellationToken);
        if (entity is null) return null;

        var wasPublic = IsPublic(entity);
        var previousImageFileName = entity.ImageFileName;
        var previousImageOwnerId = entity.ImageOwnerId;

        entity.CheckpointName = checkpoint.CheckpointName;
        entity.Description = checkpoint.Description;
        entity.Location = CreatePoint(checkpoint.Longitude, checkpoint.Latitude);
        entity.RiskLevel = checkpoint.RiskLevel;
        entity.Status = checkpoint.Status;
        entity.Visibility = checkpoint.Visibility;
        entity.ExpiresAt = checkpoint.ExpiresAt;
        entity.ReviewedByStaffId = checkpoint.ReviewedByStaffId;
        entity.UpdatedAt = checkpoint.UpdatedAt;
        if (checkpoint.ReplacementImageFileName is not null
            && checkpoint.ReplacementImageOwnerId is not null)
        {
            entity.ImageFileName = checkpoint.ReplacementImageFileName;
            entity.ImageOwnerId = checkpoint.ReplacementImageOwnerId;
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        return new CheckpointUpdateResult(
            ToData(entity),
            wasPublic,
            previousImageFileName,
            previousImageOwnerId);
    }

    public async Task<CheckpointDeleteResult?> DeleteAsync(
        Guid checkpointId,
        CancellationToken cancellationToken = default)
    {
        var entity = await _dbContext.Checkpoints.FirstOrDefaultAsync(
            item => item.CheckpointId == checkpointId,
            cancellationToken);
        if (entity is null) return null;

        var result = new CheckpointDeleteResult(
            IsPublic(entity),
            entity.CreatedByAppUserId,
            entity.ImageFileName,
            entity.ImageOwnerId);
        _dbContext.Checkpoints.Remove(entity);
        await _dbContext.SaveChangesAsync(cancellationToken);
        return result;
    }

    public async Task<CheckpointChangeRequestData?> GetPendingChangeRequestAsync(
        Guid checkpointId,
        CancellationToken cancellationToken = default)
    {
        var request = await ChangeRequestQuery()
            .FirstOrDefaultAsync(
                item => item.CheckpointId == checkpointId && item.Status == "pending",
                cancellationToken);
        return request is null ? null : ToChangeRequestData(request);
    }

    public async Task<CheckpointChangeRequestData?> GetChangeRequestAsync(
        Guid changeRequestId,
        CancellationToken cancellationToken = default)
    {
        var request = await ChangeRequestQuery().FirstOrDefaultAsync(
            item => item.ReportId == changeRequestId,
            cancellationToken);
        return request is null ? null : ToChangeRequestData(request);
    }

    public async Task<IReadOnlyList<CheckpointChangeRequestData>> GetPendingChangeRequestsAsync(
        CancellationToken cancellationToken = default)
    {
        var requests = await ChangeRequestQuery()
            .Where(item => item.Status == "pending")
            .OrderBy(item => item.CreatedAt)
            .ToListAsync(cancellationToken);
        return requests.Select(ToChangeRequestData).ToArray();
    }

    public async Task<CheckpointChangeRequestData> CreateChangeRequestAsync(
        CreateCheckpointChangeRequestData request,
        CancellationToken cancellationToken = default)
    {
        var payload = new CheckpointChangePayload(
            ChangeRequestSchema,
            request.RequestType,
            request.ProposedCheckpointName,
            request.ProposedDescription,
            request.ProposedLatitude,
            request.ProposedLongitude,
            request.ProposedRiskLevel,
            request.ProposedImageFileName,
            request.ProposedImageOwnerId,
            request.ProposedVisibility,
            request.ProposedExpiresAt);
        var entity = new Report
        {
            ReportId = request.ChangeRequestId,
            ReporterUserId = request.RequestedByAppUserId,
            CheckpointId = request.CheckpointId,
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

    public async Task<CheckpointChangeReviewResult?> ReviewChangeRequestAsync(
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
            .Include(item => item.Checkpoint).ThenInclude(item => item!.CreatedByAppUser)
            .Include(item => item.Checkpoint).ThenInclude(item => item!.CreatedByStaff)
            .Include(item => item.Checkpoint).ThenInclude(item => item!.Reports)
            .FirstOrDefaultAsync(
                item => item.ReportId == changeRequestId
                    && item.Reason.StartsWith("{\"Schema\":\"checkpoint-change-v1\""),
                cancellationToken);
        if (request is null) return null;
        if (request.Status != "pending")
            throw new InvalidOperationException("This checkpoint change request has already been reviewed.");

        var payload = ParsePayload(request.Reason);
        var checkpoint = request.Checkpoint
            ?? throw new InvalidOperationException("The checkpoint change request target is missing.");
        var wasPublic = IsPublic(checkpoint);
        string? replacedImageFileName = null;
        Guid? replacedImageOwnerId = null;
        string? discardedImageFileName = null;
        Guid? discardedImageOwnerId = null;

        if (approved && payload.RequestType == "update")
        {
            checkpoint.CheckpointName = payload.ProposedCheckpointName
                ?? throw new InvalidOperationException("The update request is incomplete.");
            checkpoint.Description = payload.ProposedDescription;
            checkpoint.Location = payload.ProposedLatitude is { } latitude
                && payload.ProposedLongitude is { } longitude
                    ? CreatePoint(longitude, latitude)
                    : throw new InvalidOperationException("The update request location is missing.");
            checkpoint.RiskLevel = payload.ProposedRiskLevel
                ?? throw new InvalidOperationException("The update request risk level is missing.");
            checkpoint.Visibility = payload.ProposedVisibility ?? checkpoint.Visibility;
            checkpoint.ExpiresAt = payload.ProposedExpiresAt;
            checkpoint.ReviewedByStaffId = reviewerStaffId;
            checkpoint.UpdatedAt = reviewedAt;
            if (payload.ProposedImageFileName is not null && payload.ProposedImageOwnerId is not null)
            {
                replacedImageFileName = checkpoint.ImageFileName;
                replacedImageOwnerId = checkpoint.ImageOwnerId;
                checkpoint.ImageFileName = payload.ProposedImageFileName;
                checkpoint.ImageOwnerId = payload.ProposedImageOwnerId;
            }
        }
        else if (approved && payload.RequestType == "delete")
        {
            checkpoint.Status = "archived";
            checkpoint.ReviewedByStaffId = reviewerStaffId;
            checkpoint.UpdatedAt = reviewedAt;
        }
        else if (!approved && payload.ProposedImageFileName is not null)
        {
            discardedImageFileName = payload.ProposedImageFileName;
            discardedImageOwnerId = payload.ProposedImageOwnerId;
        }

        request.Status = approved ? "valid" : "invalid";
        request.ReviewedByStaffId = reviewerStaffId;
        request.ReviewNote = reviewNote;
        request.ReviewedAt = reviewedAt;
        await _dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return new CheckpointChangeReviewResult(
            ToChangeRequestData(request),
            ToData(checkpoint),
            wasPublic,
            replacedImageFileName,
            replacedImageOwnerId,
            discardedImageFileName,
            discardedImageOwnerId);
    }

    private IQueryable<Checkpoint> BaseQuery()
    {
        return _dbContext.Checkpoints
            .AsNoTracking()
            .Include(item => item.CreatedByAppUser)
            .Include(item => item.CreatedByStaff)
            .Include(item => item.Reports);
    }

    private IQueryable<Report> ChangeRequestQuery() =>
        _dbContext.Reports
            .AsNoTracking()
            .Where(item => item.CheckpointId != null
                && item.Reason.StartsWith("{\"Schema\":\"checkpoint-change-v1\""))
            .Include(item => item.ReporterUser)
            .Include(item => item.Checkpoint).ThenInclude(item => item!.CreatedByAppUser)
            .Include(item => item.Checkpoint).ThenInclude(item => item!.CreatedByStaff);

    private static CheckpointData ToData(
        Checkpoint checkpoint,
        string? pendingChangeTypeOverride = null,
        string? pendingChangeStatusOverride = null)
    {
        var createdBy = checkpoint.CreatedByAppUser?.FullName
            ?? checkpoint.CreatedByStaff?.FullName;
        var pendingChange = checkpoint.Reports.FirstOrDefault(item =>
            item.Status == "pending" && TryParsePayload(item.Reason, out _));
        var pendingPayload = pendingChange is null ? null : ParsePayload(pendingChange.Reason);
        return new CheckpointData(
            checkpoint.CheckpointId,
            checkpoint.ClientRequestId,
            checkpoint.CheckpointName,
            checkpoint.Description,
            checkpoint.Location.Y,
            checkpoint.Location.X,
            checkpoint.RiskLevel,
            checkpoint.Status,
            checkpoint.ImageFileName,
            checkpoint.ImageOwnerId,
            checkpoint.CreatedByAppUserId,
            checkpoint.CreatedByStaffId,
            checkpoint.ReviewedByStaffId,
            createdBy,
            pendingChangeTypeOverride ?? pendingPayload?.RequestType,
            pendingChangeStatusOverride ?? pendingChange?.Status,
            checkpoint.CreatedAt,
            checkpoint.UpdatedAt,
            checkpoint.Visibility,
            checkpoint.ExpiresAt)
        {
            CreatorAvatarUrl = checkpoint.CreatedByAppUser?.AvatarUrl ?? checkpoint.CreatedByStaff?.AvatarUrl,
            CreatorRole = checkpoint.CreatedByAppUser?.UserType ?? checkpoint.CreatedByStaff?.Position
        };
    }

    private static CheckpointChangeRequestData ToChangeRequestData(Report request)
    {
        var payload = ParsePayload(request.Reason);
        return new(
            request.ReportId,
            request.CheckpointId ?? throw new InvalidOperationException("Checkpoint target is missing."),
            request.ReporterUserId,
            request.ReporterUser.FullName,
            payload.RequestType,
            request.Status switch { "valid" => "approved", "invalid" => "rejected", _ => "pending" },
            payload.ProposedCheckpointName,
            payload.ProposedDescription,
            payload.ProposedLatitude,
            payload.ProposedLongitude,
            payload.ProposedRiskLevel,
            payload.ProposedImageFileName,
            payload.ProposedImageOwnerId,
            request.ReviewNote,
            request.CreatedAt,
            request.ReviewedAt ?? request.CreatedAt,
            request.ReviewedAt,
            ToData(
                request.Checkpoint ?? throw new InvalidOperationException("Checkpoint target is missing."),
                request.Status == "pending" ? payload.RequestType : null,
                request.Status == "pending" ? "pending" : null),
            payload.ProposedVisibility,
            payload.ProposedExpiresAt);
    }

    private static CheckpointChangePayload ParsePayload(string reason) =>
        TryParsePayload(reason, out var payload)
            ? payload!
            : throw new InvalidOperationException("The checkpoint change request payload is invalid.");

    private static bool TryParsePayload(string reason, out CheckpointChangePayload? payload)
    {
        try
        {
            payload = JsonSerializer.Deserialize<CheckpointChangePayload>(reason);
            return payload?.Schema == ChangeRequestSchema
                && payload.RequestType is "update" or "delete";
        }
        catch (JsonException)
        {
            payload = null;
            return false;
        }
    }

    private static Point CreatePoint(double longitude, double latitude)
    {
        return new Point(longitude, latitude) { SRID = 4326 };
    }

    private static bool IsPublic(Checkpoint checkpoint)
    {
        return string.Equals(checkpoint.Status, "approved", StringComparison.OrdinalIgnoreCase)
            && string.Equals(checkpoint.Visibility, "public", StringComparison.OrdinalIgnoreCase)
            && (checkpoint.ExpiresAt is null || checkpoint.ExpiresAt > DateTime.UtcNow);
    }

    private sealed record CheckpointChangePayload(
        string Schema,
        string RequestType,
        string? ProposedCheckpointName,
        string? ProposedDescription,
        double? ProposedLatitude,
        double? ProposedLongitude,
        string? ProposedRiskLevel,
        string? ProposedImageFileName,
        Guid? ProposedImageOwnerId,
        string? ProposedVisibility = null,
        DateTime? ProposedExpiresAt = null);
}
