namespace SOS.DAL.Repositories.Models;

public sealed record MapAiAnalysisData(
    Guid AnalysisId,
    string TargetType,
    Guid TargetId,
    string ResultPayload,
    decimal? ConfidenceScore,
    string ModelVersion,
    string ReviewStatus,
    Guid? ReviewedByStaffId,
    DateTime CreatedAt);
