using SOS.DAL.Entities;

namespace SOS.BLL.Policies.Credibility;

internal static class RestoreRequestReviewPolicy
{
    public static string NormalizeRole(string role) =>
        string.Equals(role, "Admin", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(role, "Administrator", StringComparison.OrdinalIgnoreCase) ? "Administrator" :
        string.Equals(role, "Dispatcher", StringComparison.OrdinalIgnoreCase) ? "Dispatcher" :
        string.Equals(role, "MapModerator", StringComparison.OrdinalIgnoreCase) ? "MapModerator" : role;

    public static string RequireStaffRole(string role)
    {
        var normalized = NormalizeRole(role);
        if (normalized is not ("Administrator" or "Dispatcher" or "MapModerator"))
            throw new UnauthorizedAccessException("A staff role is required to manage restore requests.");
        return normalized;
    }

    public static string ResolveSourceRole(Report? report)
    {
        if (report is null || report.CommentId.HasValue || report.ReportedAppUserId.HasValue || report.ReportedStaffId.HasValue)
            return "Administrator";
        return report.SosRequestId.HasValue ? "Dispatcher" : "MapModerator";
    }
}
