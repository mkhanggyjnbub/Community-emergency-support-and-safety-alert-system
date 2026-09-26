using System;
using System.Collections.Generic;

namespace SOS.DAL.Entities;

public partial class SafetyCircle
{
    public Guid CircleId { get; set; }

    public Guid OwnerUserId { get; set; }

    public string CircleName { get; set; } = null!;

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }

    public virtual AppUser OwnerUser { get; set; } = null!;

    public virtual ICollection<SafetyCircleMember> SafetyCircleMembers { get; set; } = new List<SafetyCircleMember>();
}
