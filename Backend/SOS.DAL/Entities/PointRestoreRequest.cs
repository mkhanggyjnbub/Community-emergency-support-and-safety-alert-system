using System;
using System.Collections.Generic;

namespace SOS.DAL.Entities;

public partial class PointRestoreRequest
{
    public Guid RestoreRequestId { get; set; }

    public Guid RequesterUserId { get; set; }

    public Guid? CredibilityHistoryId { get; set; }

    public Guid? SupportPointHistoryId { get; set; }

    public string RequestContent { get; set; } = null!;

    public string Status { get; set; } = null!;

    public int? RestoredPoints { get; set; }

    public string? ReviewNote { get; set; }

    public Guid? ReviewedByStaffId { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime? ReviewedAt { get; set; }

    public virtual CredibilityHistory? CredibilityHistory { get; set; }

    public virtual AppUser RequesterUser { get; set; } = null!;

    public virtual Staff? ReviewedByStaff { get; set; }

    public virtual ICollection<SupportPointHistory> RestorationHistories { get; set; } = new List<SupportPointHistory>();

    public virtual SupportPointHistory? SupportPointHistory { get; set; }
}
