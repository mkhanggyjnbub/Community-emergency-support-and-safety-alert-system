using SOS.BLL.DTOs.Comments;
using SOS.BLL.DTOs.Reports;

namespace SOS.BLL.Services.Interfaces;

public interface IReportService
{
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
