using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SOS.DAL.Database;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Interfaces;
using SOS.DAL.Repositories.Models;

namespace SOS.DAL.Repositories.Implementations;

public sealed class MapSafetyVerificationRepository : IMapSafetyVerificationRepository
{
    private const string Schema = "map-safety-verification-v1";
    private readonly SosDbContext _dbContext;

    public MapSafetyVerificationRepository(SosDbContext dbContext) => _dbContext = dbContext;

    public async Task<SafetyVerificationData?> GetByIdAsync(
        Guid verificationId,
        CancellationToken cancellationToken = default)
    {
        var report = await VerificationQuery().FirstOrDefaultAsync(
            item => item.ReportId == verificationId,
            cancellationToken);
        return report is null ? null : ToData(report);
    }

    public Task<bool> HasResponseAsync(
        Guid userId,
        string targetType,
        Guid targetId,
        CancellationToken cancellationToken = default) =>
        VerificationQuery().AnyAsync(
            item => item.ReporterUserId == userId
                && (targetType == "checkpoint"
                    ? item.CheckpointId == targetId
                    : targetType == "dangerous_route"
                        ? item.RouteId == targetId
                        : item.ZoneId == targetId),
            cancellationToken);

    public async Task<IReadOnlyList<SafetyVerificationData>> GetByUserAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var reports = await VerificationQuery()
            .Where(item => item.ReporterUserId == userId)
            .ToListAsync(cancellationToken);
        return reports.Select(ToData).ToArray();
    }

    public async Task<SafetyVerificationData> CreateAsync(
        CreateSafetyVerificationData verification,
        CancellationToken cancellationToken = default)
    {
        var payload = new VerificationPayload(
            Schema,
            verification.Response,
            verification.Latitude,
            verification.Longitude);
        var report = new Report
        {
            ReportId = verification.VerificationId,
            ReporterUserId = verification.UserId,
            CheckpointId = verification.TargetType == "checkpoint" ? verification.TargetId : null,
            RouteId = verification.TargetType == "dangerous_route" ? verification.TargetId : null,
            ZoneId = verification.TargetType == "danger_zone" ? verification.TargetId : null,
            Reason = JsonSerializer.Serialize(payload),
            Status = "valid",
            CreatedAt = verification.CreatedAt
        };
        await _dbContext.Reports.AddAsync(report, cancellationToken);
        await _dbContext.SaveChangesAsync(cancellationToken);
        return ToData(report);
    }

    public async Task<SafetyVerificationSummaryData> GetSummaryAsync(
        string targetType,
        Guid targetId,
        CancellationToken cancellationToken = default)
    {
        var reports = await VerificationQuery()
            .Where(item => targetType == "checkpoint"
                    ? item.CheckpointId == targetId
                    : targetType == "dangerous_route"
                        ? item.RouteId == targetId
                        : item.ZoneId == targetId)
            .Select(item => item.Reason)
            .ToListAsync(cancellationToken);
        var responses = reports.Select(ParsePayload).Select(item => item.Response).ToArray();
        return new SafetyVerificationSummaryData(
            responses.Count(item => item == "dangerous"),
            responses.Count(item => item == "safe"),
            responses.Count(item => item == "unknown"));
    }

    public async Task<bool> ArchiveTargetAsync(
        string targetType,
        Guid targetId,
        DateTime updatedAt,
        CancellationToken cancellationToken = default)
    {
        if (targetType == "checkpoint")
        {
            var checkpoint = await _dbContext.Checkpoints.FirstOrDefaultAsync(
                item => item.CheckpointId == targetId && item.Status == "approved",
                cancellationToken);
            if (checkpoint is null) return false;
            checkpoint.Status = "archived";
            checkpoint.UpdatedAt = updatedAt;
        }
        else if (targetType == "dangerous_route")
        {
            var route = await _dbContext.DangerousRoutes.FirstOrDefaultAsync(
                item => item.RouteId == targetId && item.Status == "approved",
                cancellationToken);
            if (route is null) return false;
            route.Status = "archived";
            route.UpdatedAt = updatedAt;
        }
        else
        {
            var zone = await _dbContext.DangerZones.FirstOrDefaultAsync(
                item => item.ZoneId == targetId && item.Status == "approved",
                cancellationToken);
            if (zone is null) return false;
            zone.Status = "archived";
            zone.UpdatedAt = updatedAt;
        }
        await _dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<bool> ExtendTargetExpirationAsync(
        string targetType,
        Guid targetId,
        DateTime expiresAt,
        DateTime updatedAt,
        CancellationToken cancellationToken = default)
    {
        if (targetType == "checkpoint")
        {
            var checkpoint = await _dbContext.Checkpoints.FirstOrDefaultAsync(
                item => item.CheckpointId == targetId && item.Status == "approved",
                cancellationToken);
            if (checkpoint is null) return false;
            checkpoint.ExpiresAt = expiresAt;
            checkpoint.UpdatedAt = updatedAt;
        }
        else if (targetType == "dangerous_route")
        {
            var route = await _dbContext.DangerousRoutes.FirstOrDefaultAsync(
                item => item.RouteId == targetId && item.Status == "approved",
                cancellationToken);
            if (route is null) return false;
            route.ExpiresAt = expiresAt;
            route.UpdatedAt = updatedAt;
        }
        else
        {
            var zone = await _dbContext.DangerZones.FirstOrDefaultAsync(
                item => item.ZoneId == targetId && item.Status == "approved",
                cancellationToken);
            if (zone is null) return false;
            zone.ExpiresAt = expiresAt;
            zone.UpdatedAt = updatedAt;
        }
        await _dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }

    private IQueryable<Report> VerificationQuery() => _dbContext.Reports
        .AsNoTracking()
        .Where(item => item.Status == "valid"
            && item.Reason.StartsWith("{\"Schema\":\"map-safety-verification-v1\""));

    private static SafetyVerificationData ToData(Report report)
    {
        var payload = ParsePayload(report.Reason);
        return new SafetyVerificationData(
            report.ReportId,
            report.ReporterUserId,
            report.CheckpointId is not null
                ? "checkpoint"
                : report.RouteId is not null
                    ? "dangerous_route"
                    : "danger_zone",
            report.CheckpointId ?? report.RouteId ?? report.ZoneId
                ?? throw new InvalidOperationException("The verification target is missing."),
            payload.Response,
            payload.Latitude,
            payload.Longitude,
            report.CreatedAt);
    }

    private static VerificationPayload ParsePayload(string reason) =>
        JsonSerializer.Deserialize<VerificationPayload>(reason) is { Schema: Schema } payload
            ? payload
            : throw new InvalidOperationException("The safety verification payload is invalid.");

    private sealed record VerificationPayload(
        string Schema,
        string Response,
        double Latitude,
        double Longitude);
}
