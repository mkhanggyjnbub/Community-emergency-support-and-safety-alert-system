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

    public virtual AppUser? CreatedByAppUser { get; set; }

    public virtual Staff? CreatedByStaff { get; set; }

    public virtual ICollection<NotificationRecipient> NotificationRecipients { get; set; } = new List<NotificationRecipient>();
}
