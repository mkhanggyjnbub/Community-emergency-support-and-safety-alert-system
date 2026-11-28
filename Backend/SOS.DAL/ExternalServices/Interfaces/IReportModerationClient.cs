namespace SOS.DAL.ExternalServices.Interfaces;

public interface IReportModerationClient
{
    bool IsEnabled { get; }
    Task<ReportModerationAssessment> AnalyzeAsync(
        string reason, string? behavior, ReportModerationTarget target, CancellationToken cancellationToken);
}

public sealed record ReportModerationTarget(
    string Type, Guid Id, string Status, string? Name, string? Content);

public sealed record ReportModerationAssessment(
    decimal MatchScore, decimal Confidence, bool SufficientEvidence, string Explanation, string ModelVersion)
{
    public string? FindingCode { get; init; }
}
