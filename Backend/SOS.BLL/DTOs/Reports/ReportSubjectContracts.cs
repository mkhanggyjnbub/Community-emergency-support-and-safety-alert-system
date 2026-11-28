namespace SOS.BLL.DTOs.Reports;
public sealed record ReportSubjectsRequest(string? Search = null, string? Role = null, int Page = 1, int PageSize = 20, string View = "active");
public sealed record ReportSubjectResponse(Guid SubjectId, string AccountType, string Code, string FullName,
    string? Email, string Role, int ReportCount, int PendingCount, int ReviewingCount, DateTime LastReportedAt);
public sealed record ReportSubjectsResponse(IReadOnlyList<ReportSubjectResponse> Items, int TotalCount, int Page, int PageSize, int TotalPages);
public sealed record SubjectReportsRequest(string? Status = "active", int Page = 1, int PageSize = 20);
