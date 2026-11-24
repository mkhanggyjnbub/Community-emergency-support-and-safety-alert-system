namespace SOS.DAL.Entities;

public sealed class EvidenceAccessAuditLog
{
    public Guid EvidenceAccessAuditLogId { get; set; }
    public Guid EvidenceAccessRequestId { get; set; }
    public Guid? EvidenceAccessGrantId { get; set; }
    public Guid? ActorAppUserId { get; set; }
    public Guid? ActorStaffId { get; set; }
    public Guid? EvidenceId { get; set; }
    public string Action { get; set; } = null!;
    public DateTime CreatedAt { get; set; }
    public string Metadata { get; set; } = "{}";
}
