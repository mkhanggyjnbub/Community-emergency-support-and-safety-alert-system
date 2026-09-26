using System;
using System.Collections.Generic;

namespace SOS.DAL.Entities;

public partial class SupportPointHistory
{
    public Guid SupportPointHistoryId { get; set; }

    public Guid SupporterUserId { get; set; }

    public Guid? RescueRequestId { get; set; }

    public int PointDelta { get; set; }

    public int BalanceAfter { get; set; }

    public string EventType { get; set; } = null!;

    public string Reason { get; set; } = null!;

    public Guid? ApprovedByStaffId { get; set; }

    public string IdempotencyKey { get; set; } = null!;

    public DateTime CreatedAt { get; set; }

    public virtual Staff? ApprovedByStaff { get; set; }

    public virtual ICollection<PointRestoreRequest> PointRestoreRequests { get; set; } = new List<PointRestoreRequest>();

    public virtual RescueRequest? RescueRequest { get; set; }

    public virtual AppUser SupporterUser { get; set; } = null!;
}
