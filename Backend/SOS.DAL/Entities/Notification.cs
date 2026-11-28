using System;
using System.Collections.Generic;

namespace SOS.DAL.Entities;

public partial class Notification
{
    public Guid NotificationId { get; set; }

    public Guid? CreatedByAppUserId { get; set; }

    public Guid? CreatedByStaffId { get; set; }

    public string NotificationType { get; set; } = null!;

    public string Title { get; set; } = null!;

    public string Content { get; set; } = null!;

    public string? TargetType { get; set; }

    public Guid? TargetId { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime? ExpiresAt { get; set; }

    public string LifecycleStatus { get; set; } = "sent";

    public string[] TargetAudiences { get; set; } = [];

    public string RecipientScope { get; set; } = "all";

    public string? ProvinceCode { get; set; }

    public string? CommuneCode { get; set; }

    public DateTime? ScheduledAt { get; set; }

    public DateTime? ProcessingStartedAt { get; set; }

    public DateTime? SentAt { get; set; }

    public DateTime? FailedAt { get; set; }

    public string? FailureReason { get; set; }

    public int DeliveryAttempts { get; set; }

    public bool IsHiddenByCreator { get; set; }

    public virtual AppUser? CreatedByAppUser { get; set; }

    public virtual Staff? CreatedByStaff { get; set; }

    public virtual ICollection<NotificationRecipient> NotificationRecipients { get; set; } = new List<NotificationRecipient>();
}
