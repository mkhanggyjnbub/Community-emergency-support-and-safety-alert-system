using System;
using System.Collections.Generic;

namespace SOS.DAL.Entities;

public partial class ViolationBehavior
{
    public Guid BehaviorId { get; set; }

    public string BehaviorCode { get; set; } = null!;

    public string BehaviorName { get; set; } = null!;

    public string Description { get; set; } = null!;

    public string Severity { get; set; } = null!;

    public bool IsActive { get; set; }

    public string TargetActorType { get; set; } = null!;

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }

    public virtual ICollection<Penalty> Penalties { get; set; } = new List<Penalty>();

    public virtual ICollection<ViolationRecord> ViolationRecords { get; set; } = new List<ViolationRecord>();
}
