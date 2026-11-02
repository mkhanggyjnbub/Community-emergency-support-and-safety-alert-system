using System;
using System.Collections.Generic;

namespace SOS.DAL.Entities;

public partial class NotificationRecipient
{
    public Guid RecipientId { get; set; }

    public Guid NotificationId { get; set; }

    public Guid? AppUserId { get; set; }

    public Guid? StaffId { get; set; }

    public string DeliveryStatus { get; set; } = null!;

    public DateTime? DeliveredAt { get; set; }

    public DateTime? ReadAt { get; set; }

    public bool IsHidden { get; set; }

    public string? LastError { get; set; }

    public virtual AppUser? AppUser { get; set; }

    public virtual Notification Notification { get; set; } = null!;

    public virtual Staff? Staff { get; set; }
}
