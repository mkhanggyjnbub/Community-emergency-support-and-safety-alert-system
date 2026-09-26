using System;
using System.Collections.Generic;

namespace SOS.DAL.Entities;

public partial class Report
{
    public Guid ReportId { get; set; }

    public Guid ReporterUserId { get; set; }

    public Guid? CheckpointId { get; set; }

    public Guid? RouteId { get; set; }

    public Guid? ZoneId { get; set; }

    public Guid? CommentId { get; set; }

    public Guid? ReportedAppUserId { get; set; }

    public Guid? ReportedStaffId { get; set; }

    public string Reason { get; set; } = null!;

    public string Status { get; set; } = null!;

    public Guid? ReviewedByStaffId { get; set; }

    public string? ReviewNote { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime? ReviewedAt { get; set; }

    public virtual Checkpoint? Checkpoint { get; set; }

    public virtual Comment? Comment { get; set; }

    public virtual AppUser? ReportedAppUser { get; set; }

    public virtual Staff? ReportedStaff { get; set; }

    public virtual AppUser ReporterUser { get; set; } = null!;

    public virtual Staff? ReviewedByStaff { get; set; }

    public virtual DangerousRoute? Route { get; set; }

    public virtual ICollection<ViolationRecord> ViolationRecords { get; set; } = new List<ViolationRecord>();

    public virtual DangerZone? Zone { get; set; }
}
