using System;
using System.Collections.Generic;

namespace SOS.DAL.Entities;

public partial class DangerZoneCheckpoint
{
    public Guid DangerZoneCheckpointId { get; set; }

    public Guid DangerZoneId { get; set; }

    public Guid CheckpointId { get; set; }

    public DateTime CreatedAt { get; set; }

    public virtual Checkpoint Checkpoint { get; set; } = null!;

    public virtual DangerZone DangerZone { get; set; } = null!;
}
