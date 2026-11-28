using Microsoft.EntityFrameworkCore;
using SOS.DAL.Repositories.Models;
namespace SOS.DAL.Repositories.Implementations;
public sealed partial class ReportRepository
{
    public async Task<ReportParticipantData?> GetParticipantAsync(Guid reportId, string participant, CancellationToken cancellationToken)
    {
        // Resolve participants only after applying report visibility authorization.
        var report = await GetDetailAsync(reportId, cancellationToken);
        if (report is null) return null;
        Guid? userId = participant == "reporter" ? report.ReporterUserId : null;
        Guid? staffId = participant == "reviewer" ? report.ReviewedByStaffId : null;
        if (participant == "reported")
        {
            if (report.CommentId != null) userId = report.Comment?.AuthorUserId;
            else if (report.SosRequestId != null) userId = report.SosRequest?.RequesterUserId;
            else if (report.CheckpointId != null) { userId = report.Checkpoint?.CreatedByAppUserId; staffId = report.Checkpoint?.CreatedByStaffId; }
            else if (report.RouteId != null) { userId = report.Route?.CreatedByAppUserId; staffId = report.Route?.CreatedByStaffId; }
            else if (report.ZoneId != null) staffId = report.Zone?.CreatedByStaffId;
            else { userId = report.ReportedAppUserId; staffId = report.ReportedStaffId; }
        }
        else if (participant is not ("reporter" or "reviewer"))
            throw new ArgumentException("Report participant must be reporter, reviewer or reported.");
        if (userId.HasValue)
            return await _dbContext.AppUsers.AsNoTracking().Where(u => u.AppUserId == userId)
                .Select(u => new ReportParticipantData(u.AppUserId, "user", u.FullName, u.AvatarUrl,
                    u.UserType, u.Address, u.EkycVerifications.Any(v => v.Status == "approved"), u.Status))
                .SingleOrDefaultAsync(cancellationToken);
        if (staffId.HasValue)
            return await _dbContext.Staff.AsNoTracking().Where(s => s.StaffId == staffId)
                .Select(s => new ReportParticipantData(s.StaffId, "staff", s.FullName, s.AvatarUrl,
                    s.Position, null, null, s.Status))
                .SingleOrDefaultAsync(cancellationToken);
        return null;
    }
}
