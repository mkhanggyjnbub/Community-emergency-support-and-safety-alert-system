using System;
using System.Collections.Generic;

namespace SOS.DAL.Entities;

public partial class Evidence
{
    public Guid EvidenceId { get; set; }

    public Guid OwnerUserId { get; set; }

    public Guid? SosRequestId { get; set; }

    public string EvidenceTitle { get; set; } = null!;

    public string? Description { get; set; }

    public string MediaType { get; set; } = null!;

    public string FileUrl { get; set; } = null!;

    public long FileSizeBytes { get; set; }

    public DateTime? CapturedAt { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime? DeletedAt { get; set; }

    public virtual AppUser OwnerUser { get; set; } = null!;

    public virtual SosRequest? SosRequest { get; set; }
}
