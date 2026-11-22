namespace SOS.DAL.Entities;

public partial class CredibilityRestrictionRuleHistory
{
    public Guid HistoryId { get; set; }
    public Guid RestrictionRuleId { get; set; }
    public Guid UpdatedByStaffId { get; set; }
    public int PreviousVersion { get; set; }
    public int NewVersion { get; set; }
    public string OldValues { get; set; } = null!;
    public string NewValues { get; set; } = null!;
    public DateTime CreatedAt { get; set; }
    public Guid NotificationId { get; set; }
    public virtual CredibilityRestrictionRule RestrictionRule { get; set; } = null!;
    public virtual Staff UpdatedByStaff { get; set; } = null!;
    public virtual Notification Notification { get; set; } = null!;
}
