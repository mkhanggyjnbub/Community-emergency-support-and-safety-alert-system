using System;
using System.Collections.Generic;

namespace SOS.DAL.Entities;

public partial class SupporterPerformance
{
    public Guid SupporterUserId { get; set; }

    public int CompletedRescues { get; set; }

    public int CancelledRescues { get; set; }

    public decimal? AverageResponseSeconds { get; set; }

    public int CurrentSupportPoints { get; set; }

    public string LifecycleData { get; set; } = "{\"version\":1,\"events\":[],\"summary\":{}}";

    public DateTime UpdatedAt { get; set; }

    public virtual AppUser SupporterUser { get; set; } = null!;
}
