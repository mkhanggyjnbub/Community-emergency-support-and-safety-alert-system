using System;
using System.Collections.Generic;

namespace SOS.DAL.Entities;

public partial class CredibilityRestrictionRule
{
    public Guid RestrictionRuleId { get; set; }

    public string RestrictionName { get; set; } = null!;

    public int MinScore { get; set; }

    public int MaxScore { get; set; }

    public string ActionCode { get; set; } = null!;

    public string AccessType { get; set; } = null!;

    public int? MaxUsage { get; set; }

    public int? WindowMinutes { get; set; }

    public string Description { get; set; } = null!;

    public bool IsActive { get; set; }

    public DateTime EffectiveFrom { get; set; }

    public DateTime CreatedAt { get; set; }

    public Guid UpdatedByStaffId { get; set; }

    public DateTime UpdatedAt { get; set; }

    public int Version { get; set; }

    public virtual Staff UpdatedByStaff { get; set; } = null!;
}
