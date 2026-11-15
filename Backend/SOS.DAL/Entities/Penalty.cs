using System;
using System.Collections.Generic;

namespace SOS.DAL.Entities;

public partial class Penalty
{
    public Guid PenaltyId { get; set; }

    public Guid BehaviorId { get; set; }

    public string PenaltyName { get; set; } = null!;

    public int CredibilityDeduction { get; set; }

    public int SupportPointDeduction { get; set; }

    public int SuspensionMinutes { get; set; }

    public bool IsPermanentSuspension { get; set; }

    public bool IsActive { get; set; }

    public Guid CreatedByStaffId { get; set; }

    public DateTime UpdatedAt { get; set; }

    public virtual ViolationBehavior Behavior { get; set; } = null!;

    public virtual Staff CreatedByStaff { get; set; } = null!;

    public virtual ICollection<ViolationRecord> ViolationRecords { get; set; } = new List<ViolationRecord>();
}
