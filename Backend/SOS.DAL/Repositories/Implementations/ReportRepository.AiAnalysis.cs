using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SOS.DAL.Entities;
using SOS.DAL.ExternalServices.Interfaces;
using SOS.DAL.Repositories.Models;

namespace SOS.DAL.Repositories.Implementations;

public sealed partial class ReportRepository
{
    private const string ReportModerationType = "report_moderation";

    public async Task<ReportAiAnalysisData?> GetAiAnalysisAsync(Guid reportId, CancellationToken cancellationToken)
    {
        var payload = await _dbContext.AiAnalysisResults.AsNoTracking()
            .Where(item => item.ReportId == reportId && item.AnalysisType == ReportModerationType)
            .Select(item => item.ResultPayload)
            .SingleOrDefaultAsync(cancellationToken);
        return payload is null ? null : JsonSerializer.Deserialize<ReportAiAnalysisData>(payload);
    }

    public async Task<bool> SaveAiAnalysisAsync(Guid reportId, ReportModerationTarget expectedTarget,
        ReportAiAnalysisData assessment, CancellationToken cancellationToken)
    {
        await using var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);
        await LockTargetReportsAsync(expectedTarget.Type, expectedTarget.Id, cancellationToken);
        if (await ReadModerationTargetAsync(expectedTarget, cancellationToken) != expectedTarget)
            return false;

        var reports = await _dbContext.Reports.FromSqlInterpolated(
            $"SELECT * FROM report WHERE report_id = {reportId} FOR UPDATE")
            .ToListAsync(cancellationToken);
        var report = reports.SingleOrDefault();
        if (report is null) return false;

        // The create path already tracks this report. Refresh the row after locking it
        // so a staff decision made while Gemini was running cannot be overwritten.
        await _dbContext.Entry(report).ReloadAsync(cancellationToken);
        if (ReportTarget(report) != (expectedTarget.Type, expectedTarget.Id) ||
            await _dbContext.AiAnalysisResults.AnyAsync(item => item.ReportId == reportId, cancellationToken))
            return false;

        var autoReject = assessment.Recommendation == "reject" && report.Status == "pending"
            && report.ReviewedAt is null;
        if (assessment.Recommendation == "reject" && !autoReject)
            assessment = assessment with { Recommendation = "review" };

        _dbContext.AiAnalysisResults.Add(new AiAnalysisResult
        {
            AnalysisId = Guid.CreateVersion7(),
            ReportId = reportId,
            AnalysisType = ReportModerationType,
            ResultPayload = JsonSerializer.Serialize(assessment),
            ConfidenceScore = assessment.Confidence,
            ModelVersion = assessment.ModelVersion,
            ReviewStatus = "unreviewed",
            CreatedAt = assessment.CreatedAt
        });

        if (autoReject)
        {
            const string note = "Automatically rejected by AI report moderation.";
            report.Status = "invalid";
            report.ReviewedAt = assessment.CreatedAt;
            report.ReviewNote = note;
            _dbContext.SystemActivityLogs.Add(new SystemActivityLog
            {
                ActivityLogId = Guid.CreateVersion7(),
                EntityType = "report",
                EntityId = reportId,
                ActionCode = "REPORT_STATUS_UPDATE",
                Result = "success",
                CreatedAt = assessment.CreatedAt,
                Metadata = JsonSerializer.Serialize(new
                {
                    previousStatus = "pending", status = "invalid", reviewNote = note, automatic = true
                })
            });
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return autoReject;
    }

    private async Task<ReportModerationTarget?> ReadModerationTargetAsync(
        ReportModerationTarget expected, CancellationToken cancellationToken)
    {
        var id = expected.Id;
        var type = expected.Type;
        switch (type)
        {
            case "comment":
                var comments = await _dbContext.Comments.FromSqlInterpolated(
                    $"SELECT * FROM comment WHERE comment_id = {id} FOR SHARE")
                    .Select(item => new ReportModerationTarget(type, id, item.Status, null, item.Content))
                    .ToListAsync(cancellationToken);
                return comments.SingleOrDefault();
            case "checkpoint":
                var checkpoints = await _dbContext.Checkpoints.FromSqlInterpolated(
                    $"SELECT * FROM checkpoint WHERE checkpoint_id = {id} FOR SHARE")
                    .Select(item => new ReportModerationTarget(type, id, item.Status, item.CheckpointName, item.Description))
                    .ToListAsync(cancellationToken);
                return checkpoints.SingleOrDefault();
            case "dangerous_route":
                var routes = await _dbContext.DangerousRoutes.FromSqlInterpolated(
                    $"SELECT * FROM dangerous_route WHERE route_id = {id} FOR SHARE")
                    .Select(item => new ReportModerationTarget(type, id, item.Status, item.RouteName, item.Description))
                    .ToListAsync(cancellationToken);
                return routes.SingleOrDefault();
            case "danger_zone":
                var zones = await _dbContext.DangerZones.FromSqlInterpolated(
                    $"SELECT * FROM danger_zone WHERE zone_id = {id} FOR SHARE")
                    .Select(item => new ReportModerationTarget(type, id, item.Status, item.ZoneName, item.Description))
                    .ToListAsync(cancellationToken);
                return zones.SingleOrDefault();
            case "sos":
                var requests = await _dbContext.SosRequests.FromSqlInterpolated(
                    $"SELECT * FROM sos_request WHERE sos_request_id = {id} FOR SHARE")
                    .Select(item => new ReportModerationTarget(type, id, item.Status, item.DangerLevel, null))
                    .ToListAsync(cancellationToken);
                return requests.SingleOrDefault();
            default:
                return null;
        }
    }
}
