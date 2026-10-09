using System;
using System.Collections.Generic;

namespace SOS.DAL.Entities;

public partial class SosShortcut
{
    public Guid ShortcutId { get; set; }

    public Guid UserId { get; set; }

    public string ShortcutName { get; set; } = null!;

    public string? ContentTemplate { get; set; }

    public int? CountdownSeconds { get; set; }

    public bool? AutoRecordEvidence { get; set; }

    public bool? NotifyContacts { get; set; }

    public bool? NotifySafetyCircle { get; set; }

    public bool? UseContactSettings { get; set; }

    public bool IsEnabled { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }

    public virtual ICollection<SosRequest> SosRequests { get; set; } = new List<SosRequest>();

    public virtual AppUser User { get; set; } = null!;
}
