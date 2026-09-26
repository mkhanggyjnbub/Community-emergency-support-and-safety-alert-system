using System;
using System.Collections.Generic;

namespace SOS.DAL.Entities;

public partial class CredibilityHistory
{
    public Guid HistoryId { get; set; }

    public Guid UserId { get; set; }

    public Guid? RuleId { get; set; }

    public Guid? ViolationRecordId { get; set; }

    public int PointDelta { get; set; }

    public int BalanceAfter { get; set; }

    public string Reason { get; set; } = null!;

    public string IdempotencyKey { get; set; } = null!;

    public DateTime CreatedAt { get; set; }

    public virtual ICollection<PointRestoreRequest> PointRestoreRequests { get; set; } = new List<PointRestoreRequest>();

    public virtual CredibilityRule? Rule { get; set; }

    public virtual AppUser User { get; set; } = null!;

    public virtual ViolationRecord? ViolationRecord { get; set; }
}
