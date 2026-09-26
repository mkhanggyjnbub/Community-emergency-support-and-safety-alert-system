using System;
using System.Collections.Generic;

namespace SOS.DAL.Entities;

public partial class SafetyCircleMember
{
    public Guid CircleMemberId { get; set; }

    public Guid CircleId { get; set; }

    public Guid MemberUserId { get; set; }

    public string? EvocativeName { get; set; }

    public string Status { get; set; } = null!;

    public bool LocationSharingConsent { get; set; }

    public DateTime? InvitedAt { get; set; }

    public DateTime? JoinedAt { get; set; }

    public DateTime UpdatedAt { get; set; }

    public virtual SafetyCircle Circle { get; set; } = null!;

    public virtual AppUser MemberUser { get; set; } = null!;
}
