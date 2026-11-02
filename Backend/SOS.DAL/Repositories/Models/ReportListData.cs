namespace SOS.DAL.Repositories.Models;

public sealed record ReportListData(
    Guid ReportId, Guid? CheckpointId, Guid? RouteId, Guid? ZoneId, Guid? CommentId,
    Guid? ReportedAppUserId, Guid? ReportedStaffId,
    string Reason, string Status, Guid ReporterUserId, string ReporterName,
    DateTime CreatedAt, Guid? ReviewedByStaffId, string? ReviewNote, DateTime? ReviewedAt, Guid? SosRequestId = null);
