using System;
using System.Collections.Generic;

namespace SOS.DAL.Entities;

public partial class CredibilityRule
{
    public Guid RuleId { get; set; }

    public string RuleName { get; set; } = null!;

    public string EventType { get; set; } = null!;

    public int PointDelta { get; set; }

    public int? DailyPointLimit { get; set; }

    public int? MaxOccurrencesPerDay { get; set; }

    public decimal? ThresholdValue { get; set; }

    public bool IsActive { get; set; }

    public Guid CreatedByStaffId { get; set; }

    public DateTime UpdatedAt { get; set; }

    public virtual Staff CreatedByStaff { get; set; } = null!;

    public virtual ICollection<CredibilityHistory> CredibilityHistories { get; set; } = new List<CredibilityHistory>();
}
