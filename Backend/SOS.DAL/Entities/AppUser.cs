using System;
using System.Collections.Generic;
using NetTopologySuite.Geometries;

namespace SOS.DAL.Entities;

public partial class AppUser
{
    public Guid AppUserId { get; set; }

    public string ConnectionCode { get; set; } = null!;

    public string UserType { get; set; } = null!;

    public int CredibilityScore { get; set; }

    public DateOnly? DateOfBirth { get; set; }

    public string? Gender { get; set; }

    public string? Address { get; set; }

    public string? ProvinceCode { get; set; }

    public string? CommuneCode { get; set; }

    public string? SupporterStatus { get; set; }

    public bool IsAvailableForSupport { get; set; }

    public Point? SupportLocation { get; set; }

    public DateTime? SupportLocationCapturedAt { get; set; }

    public string Email { get; set; } = null!;

    public string? PhoneNumber { get; set; }

    public string FullName { get; set; } = null!;

    public string? AvatarUrl { get; set; }

    public string Status { get; set; } = null!;

    public DateTime? SuspendedFrom { get; set; }

    public DateTime? SuspendedUntil { get; set; }

    public bool SuspensionIsPermanent { get; set; }

    public DateTime? EmailVerifiedAt { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }

    public string? PasswordHash { get; set; }

    public string? GoogleSub { get; set; }

    public string ContentTemplate { get; set; } = null!;

    public int CountdownSeconds { get; set; }

    public bool AutoRecordEvidence { get; set; }

    public bool NotifyContacts { get; set; }

    public bool NotifySafetyCircle { get; set; }

    public bool UseContactSettings { get; set; }

    public DateTime SosSettingsUpdatedAt { get; set; }

    public virtual ICollection<AiAnalysisResult> AiAnalysisResults { get; set; } = new List<AiAnalysisResult>();

    public virtual ICollection<AdditionalRescueRequest> AdditionalRescueRequests { get; set; } =
        new List<AdditionalRescueRequest>();

    public virtual ICollection<AiChatLog> AiChatLogs { get; set; } = new List<AiChatLog>();

    public virtual ICollection<AuthToken> AuthTokens { get; set; } = new List<AuthToken>();

    public virtual ICollection<Checkpoint> Checkpoints { get; set; } = new List<Checkpoint>();

    public virtual ICollection<Comment> Comments { get; set; } = new List<Comment>();

    public virtual ICollection<Contact> ContactLinkedUsers { get; set; } = new List<Contact>();

    public virtual ICollection<Contact> ContactOwnerUsers { get; set; } = new List<Contact>();

    public virtual ICollection<CredibilityHistory> CredibilityHistories { get; set; } = new List<CredibilityHistory>();

    public virtual ICollection<DangerousRoute> DangerousRoutes { get; set; } = new List<DangerousRoute>();

    public virtual ICollection<EkycVerification> EkycVerifications { get; set; } = new List<EkycVerification>();

    public virtual EvidencePassword? EvidencePassword { get; set; }

    public virtual ICollection<Evidence> Evidences { get; set; } = new List<Evidence>();

    public virtual ICollection<LoginDevice> LoginDevices { get; set; } = new List<LoginDevice>();

    public virtual ICollection<NotificationRecipient> NotificationRecipients { get; set; } = new List<NotificationRecipient>();

    public virtual ICollection<Notification> Notifications { get; set; } = new List<Notification>();

    public virtual ICollection<PointRestoreRequest> PointRestoreRequests { get; set; } = new List<PointRestoreRequest>();

    public virtual ICollection<Report> ReportReportedAppUsers { get; set; } = new List<Report>();

    public virtual ICollection<Report> ReportReporterUsers { get; set; } = new List<Report>();

    public virtual ICollection<RescueRequest> RescueRequests { get; set; } = new List<RescueRequest>();

    public virtual ICollection<SafetyCircleMember> SafetyCircleMembers { get; set; } = new List<SafetyCircleMember>();

    public virtual ICollection<SafetyCircle> SafetyCircles { get; set; } = new List<SafetyCircle>();

    public virtual ICollection<SosExtensionDevice> SosExtensionDevices { get; set; } = new List<SosExtensionDevice>();

    public virtual ICollection<SosRequest> SosRequests { get; set; } = new List<SosRequest>();

    public virtual ICollection<SosShortcut> SosShortcuts { get; set; } = new List<SosShortcut>();

    public virtual ICollection<SupportPointHistory> SupportPointHistories { get; set; } = new List<SupportPointHistory>();

    public virtual ICollection<SupporterPresence> SupporterPresences { get; set; } = new List<SupporterPresence>();

    public virtual SupporterPerformance? SupporterPerformance { get; set; }

    public virtual ICollection<SystemActivityLog> SystemActivityLogs { get; set; } = new List<SystemActivityLog>();

    public virtual ICollection<ViolationRecord> ViolationRecords { get; set; } = new List<ViolationRecord>();
}
