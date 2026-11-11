namespace SOS.BLL.DTOs.Map;

public sealed record MapAiAnalysisResponse(
    Guid? AnalysisId,
    string Status,
    string? Recommendation,
    string? SuggestedRiskLevel,
    decimal? Confidence,
    bool NeedsHumanReview,
    string? Summary,
    string? Rationale,
    IReadOnlyList<string> Flags,
    string? ModelVersion,
    DateTime? CreatedAt,
    bool? ImageMatchesDescription = null,
    bool? VisibleHazard = null,
    string? EvidenceQuality = null);
