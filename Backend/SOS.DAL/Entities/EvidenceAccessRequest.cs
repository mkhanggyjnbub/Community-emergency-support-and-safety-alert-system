namespace SOS.DAL.Entities;

public sealed class EvidenceAccessRequest
{
    public Guid EvidenceAccessRequestId { get; set; }
    public Guid RequestedByStaffId { get; set; }
    public Guid TargetUserId { get; set; }
    public Guid? TargetSosRequestId { get; set; }
    public string Reason { get; set; } = null!;
    public string ScopeType { get; set; } = null!;
    public string[] RequestedPermissions { get; set; } = [];
    public string Status { get; set; } = null!;
    public DateTime CreatedAt { get; set; }
    public DateTime RequestExpiresAt { get; set; }
    public DateTime? ApprovedAt { get; set; }
    public DateTime? RejectedAt { get; set; }
    public ICollection<EvidenceAccessRequestItem> Items { get; set; } = [];
    public EvidenceAccessGrant? Grant { get; set; }
}
