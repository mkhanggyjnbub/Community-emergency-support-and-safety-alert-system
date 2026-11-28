namespace SOS.DAL.Entities;

public sealed class EvidenceAccessRequestItem
{
    public Guid EvidenceAccessRequestItemId { get; set; }
    public Guid EvidenceAccessRequestId { get; set; }
    public Guid EvidenceId { get; set; }
    public EvidenceAccessRequest Request { get; set; } = null!;
}
