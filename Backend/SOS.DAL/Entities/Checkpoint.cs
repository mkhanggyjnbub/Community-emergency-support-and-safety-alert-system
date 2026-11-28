using System;
using System.Collections.Generic;
using NetTopologySuite.Geometries;

namespace SOS.DAL.Entities;

public partial class Checkpoint
{
    public Guid CheckpointId { get; set; }

    public string CheckpointName { get; set; } = null!;

    public string? Description { get; set; }

    public Point Location { get; set; } = null!;

    public string RiskLevel { get; set; } = null!;

    public string Status { get; set; } = null!;

    public string Visibility { get; set; } = "public";

    public Guid? ClientRequestId { get; set; }

    public string? ImageFileName { get; set; }

    public Guid? ImageOwnerId { get; set; }

    public Guid? CreatedByAppUserId { get; set; }

    public Guid? CreatedByStaffId { get; set; }

    public Guid? ReviewedByStaffId { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }

    public DateTime? ExpiresAt { get; set; }

    public virtual ICollection<AiAnalysisResult> AiAnalysisResults { get; set; } = new List<AiAnalysisResult>();

    public virtual ICollection<Comment> Comments { get; set; } = new List<Comment>();

    public virtual AppUser? CreatedByAppUser { get; set; }

    public virtual Staff? CreatedByStaff { get; set; }

    public virtual ICollection<DangerZoneCheckpoint> DangerZoneCheckpoints { get; set; } = new List<DangerZoneCheckpoint>();

    public virtual ICollection<Report> Reports { get; set; } = new List<Report>();

    public virtual Staff? ReviewedByStaff { get; set; }
}
