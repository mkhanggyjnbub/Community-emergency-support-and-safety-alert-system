using System;
using System.Collections.Generic;

namespace SOS.DAL.Entities;

public partial class ViolationRecord
{
    public Guid ViolationRecordId { get; set; }

    public Guid UserId { get; set; }

    public Guid BehaviorId { get; set; }

    public Guid PenaltyId { get; set; }

    public Guid? SourceReportId { get; set; }

    public Guid? HandledByStaffId { get; set; }

    public string Status { get; set; } = null!;

    public int AppliedCredibilityDeduction { get; set; }

    public int AppliedSupportPointDeduction { get; set; }

    public int AppliedSuspensionMinutes { get; set; }

    public bool AppliedPermanentSuspension { get; set; }

    public string Reason { get; set; } = null!;

    public DateTime CreatedAt { get; set; }

    public DateTime? ResolvedAt { get; set; }

    public DateTime? SupporterSuspensionUntil { get; set; }

    public DateTime? AppealDeadline { get; set; }

    public DateTime? AccountSuspensionFrom { get; set; }

    public string? AppealReason { get; set; }

    public DateTime? AppealSubmittedAt { get; set; }

    public string? AppealDecision { get; set; }

    public string? AppealReviewNote { get; set; }

    public DateTime? AppealReviewedAt { get; set; }

    public Guid? AppealReviewedByStaffId { get; set; }

    public virtual ViolationBehavior Behavior { get; set; } = null!;

    public virtual ICollection<CredibilityHistory> CredibilityHistories { get; set; } = new List<CredibilityHistory>();

    public virtual Staff? HandledByStaff { get; set; }

    public virtual Penalty Penalty { get; set; } = null!;

    public virtual Report? SourceReport { get; set; }

    public virtual ICollection<SupportPointHistory> SupportPointHistories { get; set; } = new List<SupportPointHistory>();

    public virtual AppUser User { get; set; } = null!;
}
