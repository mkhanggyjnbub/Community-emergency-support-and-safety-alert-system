using Microsoft.EntityFrameworkCore;
using SOS.DAL.Repositories.Models;
namespace SOS.DAL.Repositories.Implementations;

public sealed partial class ReportRepository
{
    // Attribution uses the author of the reported content, never the reporter.
    // Missing/automatic authors are grouped as Unassigned rather than blaming a reviewer.
    private IQueryable<SubjectRow> SubjectRows()
    {
        var owners = VisibleReports().AsNoTracking().Select(r => new
        {
            r.ReportId, r.Status, r.CreatedAt,
            UserId = r.ReportedAppUserId ?? (r.CheckpointId != null ? r.Checkpoint!.CreatedByAppUserId
                : r.RouteId != null ? r.Route!.CreatedByAppUserId : r.CommentId != null ? (Guid?)r.Comment!.AuthorUserId
                : r.SosRequestId != null ? (Guid?)r.SosRequest!.RequesterUserId : null),
            StaffId = r.ReportedStaffId ?? (r.CheckpointId != null ? r.Checkpoint!.CreatedByStaffId
                : r.RouteId != null ? r.Route!.CreatedByStaffId : r.ZoneId != null ? r.Zone!.CreatedByStaffId : null)
        });
        return from r in owners
            join u in _dbContext.AppUsers on r.UserId equals (Guid?)u.AppUserId into users
            from u in users.DefaultIfEmpty()
            join s in _dbContext.Staff on r.StaffId equals (Guid?)s.StaffId into staff
            from s in staff.DefaultIfEmpty()
            select new SubjectRow
            {
                ReportId = r.ReportId, Status = r.Status, CreatedAt = r.CreatedAt,
                SubjectId = u != null ? u.AppUserId : s != null ? s.StaffId : Guid.Empty,
                AccountType = u != null ? "user" : s != null ? "staff" : "unassigned",
                Code = u != null ? u.ConnectionCode : s != null ? s.StaffCode : "—",
                FullName = u != null ? u.FullName : s != null ? s.FullName : "Unassigned",
                Email = u != null ? u.Email : s != null ? s.Email : null,
                Role = u != null ? u.UserType : s != null ? s.Position : "Unassigned"
            };
    }
    private IQueryable<ReportSubjectData> SubjectSummaryQuery(string? search, string? role, string view)
    {
        var rows = view == "reviewed" ? SubjectRows().Where(r => r.Status == "valid" || r.Status == "invalid")
            : view == "valid" ? SubjectRows().Where(r => r.Status == "valid")
            : SubjectRows().Where(r => r.Status == "pending" || r.Status == "reviewing");
        if (role is not null) rows = rows.Where(r => r.Role == role);
        if (search is not null)
            rows = rows.Where(r => r.Code.ToLower().Contains(search) || r.FullName.ToLower().Contains(search)
                || (r.Email != null && r.Email.ToLower().Contains(search)));
        var summaries = rows.GroupBy(r => new { r.SubjectId, r.AccountType, r.Code, r.FullName, r.Email, r.Role })
            .Select(g => new ReportSubjectData
            {
                SubjectId = g.Key.SubjectId, AccountType = g.Key.AccountType, Code = g.Key.Code,
                FullName = g.Key.FullName, Email = g.Key.Email, Role = g.Key.Role,
                ReportCount = g.Count(), PendingCount = g.Count(r => r.Status == "pending"),
                ReviewingCount = g.Count(r => r.Status == "reviewing"), LastReportedAt = g.Max(r => r.CreatedAt)
            });
        return summaries;
    }
    public async Task<(IReadOnlyList<ReportSubjectData> Items, int TotalCount)> GetSubjectsAsync(
        string? search, string? role, int page, int pageSize, CancellationToken cancellationToken, string view = "active")
    {
        var query = SubjectSummaryQuery(search, role, view);
        var total = await query.CountAsync(cancellationToken);
        var items = await query.OrderByDescending(r => r.ReportCount).ThenByDescending(r => r.LastReportedAt)
            .ThenBy(r => r.AccountType).ThenBy(r => r.SubjectId)
            .Skip(checked((page - 1) * pageSize)).Take(pageSize).ToListAsync(cancellationToken);
        return (items, total);
    }
    public async Task<(IReadOnlyList<ReportListData> Items, int TotalCount)> GetSubjectReportsAsync(
        string accountType, Guid subjectId, string? status, int page, int pageSize, CancellationToken cancellationToken)
    {
        var query = SubjectReportsQuery(accountType, subjectId, status);
        var total = await query.CountAsync(cancellationToken);
        var items = await query.OrderByDescending(r => r.CreatedAt).ThenByDescending(r => r.ReportId)
            .Skip(checked((page - 1) * pageSize)).Take(pageSize)
            .Select(r => new ReportListData(r.ReportId, r.CheckpointId, r.RouteId, r.ZoneId, r.CommentId,
                r.ReportedAppUserId, r.ReportedStaffId, r.Reason, r.Status, r.ReporterUserId,
                r.ReporterUser.FullName, r.CreatedAt, r.ReviewedByStaffId, r.ReviewNote, r.ReviewedAt, r.SosRequestId))
            .ToListAsync(cancellationToken);
        return (items, total);
    }
    private IQueryable<SOS.DAL.Entities.Report> SubjectReportsQuery(string accountType, Guid subjectId, string? status)
    {
        var ids = SubjectRows().Where(r => r.AccountType == accountType && r.SubjectId == subjectId).Select(r => r.ReportId);
        var query = VisibleReports().AsNoTracking().Where(r => ids.Contains(r.ReportId));
        if (status == "active") query = query.Where(r => r.Status == "pending" || r.Status == "reviewing");
        else if (status == "reviewed") query = query.Where(r => r.Status == "valid" || r.Status == "invalid");
        else if (status is not null) query = query.Where(r => r.Status == status);
        return query;
    }
    private sealed class SubjectRow
    {
        public Guid ReportId { get; init; }
        public string Status { get; init; } = "";
        public DateTime CreatedAt { get; init; }
        public Guid SubjectId { get; init; }
        public string AccountType { get; init; } = "";
        public string Code { get; init; } = "";
        public string FullName { get; init; } = "";
        public string? Email { get; init; }
        public string Role { get; init; } = "";
    }
}
