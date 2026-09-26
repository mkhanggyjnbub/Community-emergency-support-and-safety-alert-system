using System;
using System.Collections.Generic;

namespace SOS.DAL.Entities;

public partial class Comment
{
    public Guid CommentId { get; set; }

    public Guid AuthorUserId { get; set; }

    public Guid? CheckpointId { get; set; }

    public Guid? RouteId { get; set; }

    public Guid? ZoneId { get; set; }

    public Guid? ParentCommentId { get; set; }

    public string Content { get; set; } = null!;

    public string Status { get; set; } = null!;

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }

    public virtual ICollection<AiAnalysisResult> AiAnalysisResults { get; set; } = new List<AiAnalysisResult>();

    public virtual AppUser AuthorUser { get; set; } = null!;

    public virtual Checkpoint? Checkpoint { get; set; }

    public virtual ICollection<Comment> InverseParentComment { get; set; } = new List<Comment>();

    public virtual Comment? ParentComment { get; set; }

    public virtual ICollection<Report> Reports { get; set; } = new List<Report>();

    public virtual DangerousRoute? Route { get; set; }

    public virtual DangerZone? Zone { get; set; }
}
