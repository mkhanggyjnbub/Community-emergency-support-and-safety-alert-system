namespace SOS.DAL.Entities;

public sealed class EvidenceAccessGrant
{
    public Guid EvidenceAccessGrantId { get; set; }
    public Guid EvidenceAccessRequestId { get; set; }
    public Guid GrantedToStaffId { get; set; }
    public Guid TargetUserId { get; set; }
    public string[] Permissions { get; set; } = [];
    public DateTime GrantedAt { get; set; }
    public DateTime ExpiresAt { get; set; }
    public DateTime? RevokedAt { get; set; }
    public string Status { get; set; } = null!;
    public EvidenceAccessRequest Request { get; set; } = null!;
}
