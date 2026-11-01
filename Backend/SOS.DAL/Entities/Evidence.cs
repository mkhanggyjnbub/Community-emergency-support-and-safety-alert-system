using System;
using System.Collections.Generic;

namespace SOS.DAL.Entities;

public partial class Evidence
{
    public Guid EvidenceId { get; set; }

    public Guid OwnerUserId { get; set; }

    public Guid? SosRequestId { get; set; }

    public Guid EvidenceGroupId { get; set; }

    public int VersionNumber { get; set; }

    public string VersionStatus { get; set; } = null!;

    public string EvidenceTitle { get; set; } = null!;

    public string? Description { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime? DeletedAt { get; set; }

    public DateTime? HiddenAt { get; set; }

    public virtual ICollection<EvidenceAttachment> Attachments { get; set; } = new List<EvidenceAttachment>();

    public virtual AppUser OwnerUser { get; set; } = null!;

    public virtual SosRequest? SosRequest { get; set; }
}
