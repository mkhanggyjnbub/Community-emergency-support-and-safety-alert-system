using System;
using System.Collections.Generic;

namespace SOS.DAL.Entities;

public partial class EkycVerification
{
    public Guid VerificationId { get; set; }

    public Guid AppUserId { get; set; }

    public string? ProviderReference { get; set; }

    public string Status { get; set; } = null!;

    public string? DocumentReference { get; set; }

    public DateTime SubmittedAt { get; set; }

    public DateTime? ReviewedAt { get; set; }

    public Guid? ReviewedByStaffId { get; set; }

    public string? RejectionReason { get; set; }

    public virtual AppUser AppUser { get; set; } = null!;

    public virtual Staff? ReviewedByStaff { get; set; }
}
