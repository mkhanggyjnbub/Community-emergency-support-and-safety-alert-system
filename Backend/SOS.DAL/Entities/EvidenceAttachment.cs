namespace SOS.DAL.Entities;

public sealed class EvidenceAttachment
{
    public Guid EvidenceAttachmentId { get; set; }

    public Guid EvidenceId { get; set; }

    public string MediaType { get; set; } = null!;

    public string FileUrl { get; set; } = null!;

    public long FileSizeBytes { get; set; }

    public DateTime? CapturedAt { get; set; }

    public int SortOrder { get; set; }

    public DateTime CreatedAt { get; set; }

    public Evidence Evidence { get; set; } = null!;
}
