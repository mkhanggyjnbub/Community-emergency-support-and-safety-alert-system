namespace SOS.DAL.ExternalServices.Models;

public sealed record MapHazardPoint(double Latitude, double Longitude);

public sealed record MapHazardEvidenceImage(
    byte[] Bytes,
    string ContentType);

public sealed record MapHazardAiRequest(
    string TargetType,
    Guid TargetId,
    string Name,
    string? Description,
    string ClaimedRiskLevel,
    IReadOnlyList<MapHazardPoint> Geometry,
    DateTime CreatedAt,
    DateTime? ExpiresAt,
    MapHazardEvidenceImage? EvidenceImage = null);

public sealed record MapHazardAiResult(
    string Recommendation,
    string SuggestedRiskLevel,
    decimal Confidence,
    bool NeedsHumanReview,
    string Summary,
    string Rationale,
    IReadOnlyList<string> Flags,
    bool? ImageMatchesDescription = null,
    bool? VisibleHazard = null,
    string? EvidenceQuality = null,
    IReadOnlyList<string>? ObservedEvidence = null,
    string? DescriptionMatchBasis = null,
    string? RiskLevelBasis = null,
    string? RecommendationBasis = null,
    IReadOnlyList<string>? Limitations = null);
