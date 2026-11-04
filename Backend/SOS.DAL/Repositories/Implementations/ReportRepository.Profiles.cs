using Microsoft.EntityFrameworkCore;
using SOS.DAL.Repositories.Models;
namespace SOS.DAL.Repositories.Implementations;
public sealed partial class ReportRepository
{
    public Task<ReportParticipantData?> GetParticipantAsync(Guid reportId, string participant, CancellationToken cancellationToken)
    {
        var query = _dbContext.Reports.AsNoTracking().Where(r => r.ReportId == reportId);
        // Scope profiles to a participant in this report, rather than accepting arbitrary account IDs.
        if (participant == "reporter")
            return query.Select(r => new ReportParticipantData(r.ReporterUserId, "user", r.ReporterUser.FullName,
                r.ReporterUser.AvatarUrl, r.ReporterUser.UserType, r.ReporterUser.Address,
                r.ReporterUser.EkycVerifications.Any(v => v.Status == "approved"), r.ReporterUser.Status))
                .SingleOrDefaultAsync(cancellationToken);
        if (participant == "reviewer")
            return query.Where(r => r.ReviewedByStaffId != null).Select(r => new ReportParticipantData(r.ReviewedByStaffId!.Value,
                "staff", r.ReviewedByStaff!.FullName, r.ReviewedByStaff.AvatarUrl, r.ReviewedByStaff.Position,
                null, null, r.ReviewedByStaff.Status)).SingleOrDefaultAsync(cancellationToken);
        throw new ArgumentException("Report participant must be reporter or reviewer.");
    }
}
