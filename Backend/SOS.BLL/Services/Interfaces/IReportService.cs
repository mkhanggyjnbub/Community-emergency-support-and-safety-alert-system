using SOS.BLL.DTOs.Comments;
using SOS.BLL.DTOs.Reports;

namespace SOS.BLL.Services.Interfaces;

public interface IReportService
{
    Task<ReportSubjectsResponse> GetSubjectsAsync(ReportSubjectsRequest request, CancellationToken cancellationToken);
    Task<ReportListResponse> GetSubjectReportsAsync(string accountType, Guid subjectId, SubjectReportsRequest request, CancellationToken cancellationToken);
    Task<ReportParticipantProfileResponse> GetParticipantProfileAsync(Guid reportId, string participant, CancellationToken cancellationToken);
    Task<ReportTargetResponse> GetTargetAsync(Guid reportId, CancellationToken cancellationToken);
    Task<ReportDetailResponse> GetByIdAsync(Guid reportId, CancellationToken cancellationToken);
    Task<UpdatedReportStatusResponse> UpdateStatusAsync(Guid reportId, Guid reviewerStaffId,
        UpdateReportStatusRequest request, CancellationToken cancellationToken);

    Task<CreatedReportResponse> CreateAsync(Guid reporterUserId, CreateReportRequest request,
        CancellationToken cancellationToken);

    Task<ReportSubmissionAccessResponse> GetSubmissionAccessAsync(
        Guid reporterUserId,
        CancellationToken cancellationToken);

    Task<ReportListResponse> GetAsync(ReportListRequest request, CancellationToken cancellationToken);

    Task<CommentReportResponse> CreateCommentReportAsync(
        Guid reporterUserId,
        Guid commentId,
        string reason,
        CancellationToken cancellationToken);

    Task<CommentReportListResponse> GetCommentReportsAsync(
        CommentReportListRequest request,
        CancellationToken cancellationToken);

    Task ReviewCommentReportAsync(
        Guid reportId,
        Guid reviewerStaffId,
        ReviewCommentReportRequest request,
        CancellationToken cancellationToken);
}
