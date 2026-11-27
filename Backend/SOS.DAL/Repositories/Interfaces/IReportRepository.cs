using SOS.DAL.Entities;
using SOS.DAL.ExternalServices.Interfaces;
using SOS.DAL.Repositories.Models;

namespace SOS.DAL.Repositories.Interfaces;

public interface IReportRepository : IGenericRepository<Report>
{
    Task<Guid> ResolveSupporterReportTargetAsync(Guid reporterUserId, Guid rescueRequestId,
        DateTime now, CancellationToken cancellationToken);
    Task<int> CountCreatedByReporterSinceAsync(Guid reporterUserId, DateTime since,
        CancellationToken cancellationToken);
    Task<(IReadOnlyList<ReportSubjectData> Items, int TotalCount)> GetSubjectsAsync(string? search, string? role,
        int page, int pageSize, CancellationToken cancellationToken, string view = "active");
    Task<(IReadOnlyList<ReportListData> Items, int TotalCount)> GetSubjectReportsAsync(string accountType, Guid subjectId,
        string? status, int page, int pageSize, CancellationToken cancellationToken);
    Task<ReportParticipantData?> GetParticipantAsync(Guid reportId, string participant, CancellationToken cancellationToken);
    Task<ReportAiAnalysisData?> GetAiAnalysisAsync(Guid reportId, CancellationToken cancellationToken);
    Task<bool> SaveAiAnalysisAsync(Guid reportId, ReportModerationTarget expectedTarget,
        ReportAiAnalysisData assessment, CancellationToken cancellationToken);
    Task<Guid?> GetSupporterReportSosIdAsync(Report report, CancellationToken cancellationToken);
    Task<Report?> GetDetailAsync(Guid reportId, CancellationToken cancellationToken);
    Task<IReadOnlyList<SystemActivityLog>> GetStatusHistoryAsync(Guid reportId, CancellationToken cancellationToken);
    Task<ReportPenaltyContext?> GetPenaltyContextAsync(Guid reportId, CancellationToken cancellationToken);
    Task<ReportStatusWriteResult> ConcludeValidAsync(Guid reportId, Guid reviewerStaffId,
        string expectedStatus, DateTime? expectedReviewedAt, string reviewNote, DateTime reviewedAt,
        Guid? behaviorId, Guid? penaltyId, int? expectedDeduction, CancellationToken cancellationToken);
    Task<Report?> CreateWithBehaviorAsync(Guid reporterUserId, string targetType, Guid targetId, string reason,
        DateTime createdAt, Guid behaviorId, string? imageUrl, CancellationToken cancellationToken);
    Task<ReportStatusWriteResult> UpdateStatusAsync(Guid reportId, Guid reviewerStaffId,
        string expectedStatus, DateTime? expectedReviewedAt, string status, string? reviewNote,
        DateTime reviewedAt, CancellationToken cancellationToken);

    Task<Report?> CreateWithImageIfNoActiveReportAsync(Guid reporterUserId, string targetType, Guid targetId,
        string reason, DateTime createdAt, string? imageUrl, CancellationToken cancellationToken);

    Task<Report?> CreateIfNoActiveReportAsync(
        Guid reporterUserId, string targetType, Guid targetId, string reason,
        DateTime createdAt, CancellationToken cancellationToken);

    Task<(IReadOnlyList<ReportListData> Items, int TotalCount)> GetReportsAsync(
        string? targetType, Guid? targetId, string? status, int page, int pageSize,
        CancellationToken cancellationToken);

    Task<bool> HasPendingCommentReportAsync(
        Guid reporterUserId,
        Guid commentId,
        CancellationToken cancellationToken);

    Task<Report> CreateCommentReportAsync(
        Guid reporterUserId,
        Guid commentId,
        string reason,
        DateTime createdAt,
        CancellationToken cancellationToken);

    Task<(IReadOnlyList<CommentReportData> Items, int TotalCount)> GetCommentReportsAsync(
        Guid? commentId,
        string status,
        int page,
        int pageSize,
        CancellationToken cancellationToken);

}
