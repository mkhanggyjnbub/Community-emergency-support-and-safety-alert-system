using Microsoft.EntityFrameworkCore;
using SOS.DAL.Database;
using SOS.DAL.Entities;

namespace SOS.DAL.Repositories.Implementations;

internal static class RestoreRequestQueries
{
    public static IQueryable<PointRestoreRequest> ForStaff(SosDbContext db, string role)
    {
        var query = db.PointRestoreRequests.AsNoTracking().Where(request =>
            (request.CredibilityHistoryId != null && request.CredibilityHistory!.UserId == request.RequesterUserId &&
                !request.CredibilityHistory.IdempotencyKey.StartsWith(ViolationRecord.AppealAnchorPrefix)) ||
            (request.SupportPointHistoryId != null && request.SupportPointHistory!.SupporterUserId == request.RequesterUserId));
        var reportIds = ReportRepository.ForStaffRole(db.Reports, role).Select(report => (Guid?)report.ReportId);

        return role switch
        {
            "Administrator" => query.Where(request =>
                request.CredibilityHistoryId != null
                    ? request.CredibilityHistory!.ViolationRecord!.SourceReportId == null ||
                      reportIds.Contains(request.CredibilityHistory.ViolationRecord.SourceReportId)
                    : request.SupportPointHistory!.ViolationRecord!.SourceReportId == null ||
                      reportIds.Contains(request.SupportPointHistory.ViolationRecord.SourceReportId)),
            "Dispatcher" or "MapModerator" => query.Where(request =>
                reportIds.Contains(request.CredibilityHistoryId != null
                    ? request.CredibilityHistory!.ViolationRecord!.SourceReportId
                    : request.SupportPointHistory!.ViolationRecord!.SourceReportId)),
            _ => query.Where(request => false)
        };
    }
}
