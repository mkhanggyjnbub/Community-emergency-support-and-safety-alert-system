namespace SOS.DAL.Entities;

public partial class FeatureUsageEvent
{
    public Guid UsageEventId { get; set; }
    public Guid UserId { get; set; }
    public string FeatureCode { get; set; } = null!;
    public string RequestId { get; set; } = null!;
    public string Status { get; set; } = "reserved";
    public DateTime? OccurredAt { get; set; }
    public DateTime ReservationExpiresAt { get; set; }
    public DateTime CreatedAt { get; set; }
    public virtual AppUser User { get; set; } = null!;
}
