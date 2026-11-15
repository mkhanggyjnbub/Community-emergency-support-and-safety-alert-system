using Microsoft.EntityFrameworkCore;
using SOS.DAL.Database;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Interfaces;
using SOS.DAL.Repositories.Models;

namespace SOS.DAL.Repositories.Implementations;

public sealed class MapAiAnalysisRepository(SosDbContext dbContext) : IMapAiAnalysisRepository
{
    public async Task<MapAiAnalysisData?> GetLatestAsync(
        string targetType,
        Guid targetId,
        CancellationToken cancellationToken = default)
    {
        var query = TargetQuery(targetType, targetId);
        var entity = await query.AsNoTracking()
            .OrderByDescending(item => item.CreatedAt)
            .ThenByDescending(item => item.AnalysisId)
            .FirstOrDefaultAsync(cancellationToken);
        return entity is null ? null : ToData(entity, targetType, targetId);
    }

    public async Task<MapAiAnalysisData> CreateAsync(
        string targetType,
        Guid targetId,
        string resultPayload,
        decimal confidenceScore,
        string modelVersion,
        DateTime createdAt,
        CancellationToken cancellationToken = default)
    {
        var entity = new AiAnalysisResult
        {
            AnalysisId = Guid.CreateVersion7(),
            AnalysisType = "danger_assessment",
            ResultPayload = resultPayload,
            ConfidenceScore = confidenceScore,
            ModelVersion = modelVersion,
            ReviewStatus = "unreviewed",
            CreatedAt = createdAt
        };
        SetTarget(entity, targetType, targetId);
        dbContext.AiAnalysisResults.Add(entity);
        await dbContext.SaveChangesAsync(cancellationToken);
        return ToData(entity, targetType, targetId);
    }

    private IQueryable<AiAnalysisResult> TargetQuery(string targetType, Guid targetId) =>
        targetType switch
        {
            "checkpoint" => dbContext.AiAnalysisResults.Where(item =>
                item.AnalysisType == "danger_assessment" && item.CheckpointId == targetId),
            "dangerous_route" => dbContext.AiAnalysisResults.Where(item =>
                item.AnalysisType == "danger_assessment" && item.RouteId == targetId),
            _ => throw new ArgumentException("AI analysis target type is invalid.", nameof(targetType))
        };

    private static void SetTarget(AiAnalysisResult entity, string targetType, Guid targetId)
    {
        switch (targetType)
        {
            case "checkpoint": entity.CheckpointId = targetId; break;
            case "dangerous_route": entity.RouteId = targetId; break;
            default: throw new ArgumentException("AI analysis target type is invalid.", nameof(targetType));
        }
    }

    private static MapAiAnalysisData ToData(
        AiAnalysisResult entity,
        string targetType,
        Guid targetId) =>
        new(
            entity.AnalysisId,
            targetType,
            targetId,
            entity.ResultPayload,
            entity.ConfidenceScore,
            entity.ModelVersion,
            entity.ReviewStatus,
            entity.ReviewedByStaffId,
            entity.CreatedAt);
}
