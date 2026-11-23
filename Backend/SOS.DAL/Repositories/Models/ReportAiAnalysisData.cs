namespace SOS.DAL.Repositories.Models;

public sealed record ReportAiAnalysisData(
    decimal MatchScore, decimal Confidence, bool SufficientEvidence, string Explanation,
    string ModelVersion, string Recommendation, DateTime CreatedAt)
{
    public string? FindingCode { get; init; }
}
