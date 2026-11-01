namespace SOS.DAL.Repositories.Models;

public sealed record CommentReportData(
    Guid ReportId,
    Guid CommentId,
    string Reason,
    string Status,
    Guid ReporterUserId,
    string ReporterName,
    Guid CommentAuthorUserId,
    string CommentAuthorName,
    string CommentContent,
    Guid? CheckpointId,
    Guid? RouteId,
    Guid? ZoneId,
    DateTime CreatedAt,
    Guid? ReviewedByStaffId,
    string? ReviewNote,
    DateTime? ReviewedAt);
