using System;
using System.Collections.Generic;

namespace SOS.DAL.Entities;

public partial class AiAnalysisResult
{
    public Guid AnalysisId { get; set; }

    public Guid? TargetAppUserId { get; set; }

    public Guid? TargetStaffId { get; set; }

    public Guid? CheckpointId { get; set; }

    public Guid? RouteId { get; set; }

    public Guid? ZoneId { get; set; }

    public Guid? CommentId { get; set; }

    public string AnalysisType { get; set; } = null!;

    public string ResultPayload { get; set; } = null!;

    public decimal? ConfidenceScore { get; set; }

    public string ModelVersion { get; set; } = null!;

    public string ReviewStatus { get; set; } = null!;

    public Guid? ReviewedByStaffId { get; set; }

    public DateTime CreatedAt { get; set; }

    public virtual Checkpoint? Checkpoint { get; set; }

    public virtual Comment? Comment { get; set; }

    public virtual Staff? ReviewedByStaff { get; set; }

    public virtual DangerousRoute? Route { get; set; }

    public virtual AppUser? TargetAppUser { get; set; }

    public virtual Staff? TargetStaff { get; set; }

    public virtual DangerZone? Zone { get; set; }
}
