using System;
using System.Collections.Generic;
using NetTopologySuite.Geometries;

namespace SOS.DAL.Entities;

public partial class DangerZone
{
    public Guid ZoneId { get; set; }

    public string ZoneName { get; set; } = null!;

    public string? Description { get; set; }

    public string CreatedType { get; set; } = null!;

    public Guid? CreatedByStaffId { get; set; }

    public Polygon BoundaryGeometry { get; set; } = null!;

    public string RiskLevel { get; set; } = null!;

    public string Status { get; set; } = null!;

    public DateTime? ExpiresAt { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }

    public virtual ICollection<AiAnalysisResult> AiAnalysisResults { get; set; } = new List<AiAnalysisResult>();

    public virtual ICollection<Comment> Comments { get; set; } = new List<Comment>();

    public virtual Staff? CreatedByStaff { get; set; }

    public virtual ICollection<DangerZoneCheckpoint> DangerZoneCheckpoints { get; set; } = new List<DangerZoneCheckpoint>();

    public virtual ICollection<Report> Reports { get; set; } = new List<Report>();
}
