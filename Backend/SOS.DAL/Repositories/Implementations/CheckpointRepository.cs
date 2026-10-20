using Microsoft.EntityFrameworkCore;
using NetTopologySuite.Geometries;
using SOS.DAL.Database;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Interfaces;
using SOS.DAL.Repositories.Models;

namespace SOS.DAL.Repositories.Implementations;

public sealed class CheckpointRepository : ICheckpointRepository
{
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
            query = query.Where(item => item.Status == "approved");

        var checkpoints = await query
            .OrderByDescending(item => item.CreatedAt)
            .ToListAsync(cancellationToken);
        return checkpoints.Select(ToData).ToArray();
    }

    public async Task<CheckpointData?> GetDetailAsync(
        Guid checkpointId,
        bool includeUnapproved,
        CancellationToken cancellationToken = default)
    {
        var checkpoint = await BaseQuery().FirstOrDefaultAsync(
            item => item.CheckpointId == checkpointId
                && (includeUnapproved || item.Status == "approved"),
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
            ImageFileName = checkpoint.ImageFileName,
            ImageOwnerId = checkpoint.ImageOwnerId,
            CreatedByAppUserId = checkpoint.CreatedByAppUserId,
            CreatedByStaffId = checkpoint.CreatedByStaffId,
            ReviewedByStaffId = checkpoint.ReviewedByStaffId,
            CreatedAt = checkpoint.CreatedAt,
            UpdatedAt = checkpoint.UpdatedAt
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
            entity.ImageFileName,
            entity.ImageOwnerId);
        _dbContext.Checkpoints.Remove(entity);
        await _dbContext.SaveChangesAsync(cancellationToken);
        return result;
    }

    private IQueryable<Checkpoint> BaseQuery()
    {
        return _dbContext.Checkpoints
            .AsNoTracking()
            .Include(item => item.CreatedByAppUser)
            .Include(item => item.CreatedByStaff);
    }

    private static CheckpointData ToData(Checkpoint checkpoint)
    {
        var createdBy = checkpoint.CreatedByAppUser?.FullName
            ?? checkpoint.CreatedByStaff?.FullName;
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
            checkpoint.CreatedAt,
            checkpoint.UpdatedAt);
    }

    private static Point CreatePoint(double longitude, double latitude)
    {
        return new Point(longitude, latitude) { SRID = 4326 };
    }

    private static bool IsPublic(Checkpoint checkpoint)
    {
        return string.Equals(checkpoint.Status, "approved", StringComparison.OrdinalIgnoreCase);
    }
}
