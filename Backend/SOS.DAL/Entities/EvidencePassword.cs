using System;
using System.Collections.Generic;

namespace SOS.DAL.Entities;

public partial class EvidencePassword
{
    public Guid UserId { get; set; }

    public string PasswordHash { get; set; } = null!;

    public bool IsEnabled { get; set; }

    public int FailedAttemptCount { get; set; }

    public DateTime? LockedUntil { get; set; }

    public DateTime UpdatedAt { get; set; }

    public virtual AppUser User { get; set; } = null!;
}
