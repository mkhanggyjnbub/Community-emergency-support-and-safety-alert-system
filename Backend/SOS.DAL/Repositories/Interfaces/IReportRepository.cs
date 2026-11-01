using SOS.DAL.Entities;
using SOS.DAL.Repositories.Models;

namespace SOS.DAL.Repositories.Interfaces;

public interface IReportRepository : IGenericRepository<Report>
{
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

    Task<bool> ReviewCommentReportAsync(
        Guid reportId,
        Guid reviewerStaffId,
        string status,
        string? reviewNote,
        DateTime reviewedAt,
        CancellationToken cancellationToken);
}
