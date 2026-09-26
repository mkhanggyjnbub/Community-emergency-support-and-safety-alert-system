using System;
using System.Collections.Generic;
using System.Net;

namespace SOS.DAL.Entities;

public partial class SystemActivityLog
{
    public Guid ActivityLogId { get; set; }

    public Guid? ActorAppUserId { get; set; }

    public Guid? ActorStaffId { get; set; }

    public string ActionCode { get; set; } = null!;

    public string? EntityType { get; set; }

    public Guid? EntityId { get; set; }

    public string Result { get; set; } = null!;

    public Guid? RequestId { get; set; }

    public IPAddress? IpAddress { get; set; }

    public string? Metadata { get; set; }

    public DateTime CreatedAt { get; set; }

    public virtual AppUser? ActorAppUser { get; set; }

    public virtual Staff? ActorStaff { get; set; }
}
