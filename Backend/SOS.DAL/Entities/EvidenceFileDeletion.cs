namespace SOS.DAL.Entities;

public sealed class EvidenceFileDeletion
{
    public Guid OwnerUserId { get; set; }
    public string FileName { get; set; } = null!;
    public DateTime QueuedAt { get; set; }
}
