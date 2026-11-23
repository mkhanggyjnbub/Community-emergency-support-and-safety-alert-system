namespace SOS.DAL.ExternalServices.Models;

public static class ReportModerationFindings
{
    private static readonly Dictionary<string, string> Explanations = new(StringComparer.Ordinal)
    {
        ["behavior_supported"] = "The supplied record contains evidence that supports the reported behavior.",
        ["partial_match"] = "Some details match the report, but the supplied record does not establish the full allegation.",
        ["behavior_not_observed"] = "The reported behavior is not visible in the supplied record.",
        ["record_contradicts_report"] = "The supplied record contradicts the reported behavior.",
        ["more_evidence_needed"] = "The supplied record does not contain enough evidence to assess the allegation."
    };

    public static IEnumerable<string> Codes => Explanations.Keys;

    public static string? GetExplanation(string? code) =>
        code is not null && Explanations.TryGetValue(code, out var explanation) ? explanation : null;
}
