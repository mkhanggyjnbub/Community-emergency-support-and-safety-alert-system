using System;
using System.Collections.Generic;

namespace SOS.DAL.Entities;

public partial class AuthToken
{
    public Guid TokenId { get; set; }

    public Guid? AppUserId { get; set; }

    public Guid? StaffId { get; set; }

    public Guid? ContextId { get; set; }

    public string Purpose { get; set; } = null!;

    public string TokenHash { get; set; } = null!;

    public DateTime ExpiresAt { get; set; }

    public DateTime? UsedAt { get; set; }

    public int AttemptCount { get; set; }

    public DateTime CreatedAt { get; set; }

    public virtual AppUser? AppUser { get; set; }

    public virtual Staff? Staff { get; set; }
}
