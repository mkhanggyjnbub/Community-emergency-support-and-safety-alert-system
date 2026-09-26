using System;
using System.Collections.Generic;

namespace SOS.DAL.Entities;

public partial class Staff
{
    public Guid StaffId { get; set; }

    public string StaffCode { get; set; } = null!;

    public string Position { get; set; } = null!;

    public string? AssignedArea { get; set; }

    public Guid? CreatedByStaffId { get; set; }

    public bool MustChangePassword { get; set; }

    public string Email { get; set; } = null!;

    public string? PhoneNumber { get; set; }

    public string FullName { get; set; } = null!;

    public string? AvatarUrl { get; set; }

    public string Status { get; set; } = null!;

    public DateTime? EmailVerifiedAt { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }

    public string? PasswordHash { get; set; }

    public string? GoogleSub { get; set; }

    public virtual ICollection<AiAnalysisResult> AiAnalysisResultReviewedByStaffs { get; set; } = new List<AiAnalysisResult>();

    public virtual ICollection<AiAnalysisResult> AiAnalysisResultTargetStaffs { get; set; } = new List<AiAnalysisResult>();

    public virtual ICollection<AuthToken> AuthTokens { get; set; } = new List<AuthToken>();

    public virtual ICollection<Checkpoint> CheckpointCreatedByStaffs { get; set; } = new List<Checkpoint>();

    public virtual ICollection<Checkpoint> CheckpointReviewedByStaffs { get; set; } = new List<Checkpoint>();

    public virtual Staff? CreatedByStaff { get; set; }

    public virtual ICollection<CredibilityRestrictionRule> CredibilityRestrictionRules { get; set; } = new List<CredibilityRestrictionRule>();

    public virtual ICollection<CredibilityRule> CredibilityRules { get; set; } = new List<CredibilityRule>();

    public virtual ICollection<DangerZone> DangerZones { get; set; } = new List<DangerZone>();

    public virtual ICollection<DangerousRoute> DangerousRouteCreatedByStaffs { get; set; } = new List<DangerousRoute>();

    public virtual ICollection<DangerousRoute> DangerousRouteReviewedByStaffs { get; set; } = new List<DangerousRoute>();

    public virtual ICollection<EkycVerification> EkycVerifications { get; set; } = new List<EkycVerification>();

    public virtual ICollection<Staff> InverseCreatedByStaff { get; set; } = new List<Staff>();

    public virtual ICollection<LoginDevice> LoginDevices { get; set; } = new List<LoginDevice>();

    public virtual ICollection<NotificationRecipient> NotificationRecipients { get; set; } = new List<NotificationRecipient>();

    public virtual ICollection<Notification> Notifications { get; set; } = new List<Notification>();

    public virtual ICollection<Penalty> Penalties { get; set; } = new List<Penalty>();

    public virtual ICollection<PointRestoreRequest> PointRestoreRequests { get; set; } = new List<PointRestoreRequest>();

    public virtual ICollection<Report> ReportReportedStaffs { get; set; } = new List<Report>();

    public virtual ICollection<Report> ReportReviewedByStaffs { get; set; } = new List<Report>();

    public virtual ICollection<RescueRequest> RescueRequests { get; set; } = new List<RescueRequest>();

    public virtual ICollection<SupportPointHistory> SupportPointHistories { get; set; } = new List<SupportPointHistory>();

    public virtual ICollection<SystemActivityLog> SystemActivityLogs { get; set; } = new List<SystemActivityLog>();

    public virtual ICollection<ViolationRecord> ViolationRecords { get; set; } = new List<ViolationRecord>();
}
