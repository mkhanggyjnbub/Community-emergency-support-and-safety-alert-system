namespace SOS.DAL.Repositories.Models;
public sealed class ReportSubjectData
{
    public Guid SubjectId { get; init; }
    public string AccountType { get; init; } = "";
    public string Code { get; init; } = "";
    public string FullName { get; init; } = "";
    public string? Email { get; init; }
    public string Role { get; init; } = "";
    public int ReportCount { get; init; }
    public int PendingCount { get; init; }
    public int ReviewingCount { get; init; }
    public DateTime LastReportedAt { get; init; }
}
