namespace SOS.DAL.Entities;
public sealed class SupporterRegistration
{
    public Guid RegistrationId { get; set; }
    public Guid AppUserId { get; set; }
    public string Status { get; set; } = "pending";
    public string? Reason { get; set; }
    public DateTime SubmittedAt { get; set; }
    public DateTime? ReviewedAt { get; set; }
    public Guid? ReviewedByStaffId { get; set; }
    public string? RejectionReason { get; set; }
    public string ApplicationType { get; set; } = "initial";
    public Guid? DemotionEventId { get; set; }
    public int? SupportPointsAtSubmission { get; set; }
    public int? CredibilityScoreAtSubmission { get; set; }
    public string? ReviewNote { get; set; }
}
