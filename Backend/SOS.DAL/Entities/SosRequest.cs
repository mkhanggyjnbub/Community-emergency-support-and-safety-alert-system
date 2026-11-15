using System;
using System.Collections.Generic;
using NetTopologySuite.Geometries;

namespace SOS.DAL.Entities;

public partial class SosRequest
{
    public Guid SosRequestId { get; set; }

    public Guid RequesterUserId { get; set; }

    public Guid? ShortcutId { get; set; }

    public Guid? ExtensionDeviceId { get; set; }

    public string MessageSnapshot { get; set; } = null!;

    public string SettingsSnapshot { get; set; } = null!;

    public Point Location { get; set; } = null!;

    public DateTime LocationCapturedAt { get; set; }

    public decimal? LocationAccuracyM { get; set; }

    public string DangerLevel { get; set; } = null!;

    public string Status { get; set; } = null!;

    public DateTime TriggeredAt { get; set; }

    public DateTime? ClosedAt { get; set; }

    public string? CloseReasonCode { get; set; }

    public string? CloseReasonDetail { get; set; }

    public Point? LastLocation { get; set; }

    public DateTime? LastLocationCapturedAt { get; set; }

    public virtual ICollection<Evidence> Evidences { get; set; } = new List<Evidence>();

    public virtual ICollection<AdditionalRescueRequest> AdditionalRescueRequests { get; set; } =
        new List<AdditionalRescueRequest>();

    public virtual SosExtensionDevice? ExtensionDevice { get; set; }

    public virtual AppUser RequesterUser { get; set; } = null!;

    public virtual ICollection<RescueRequest> RescueRequests { get; set; } = new List<RescueRequest>();

    public virtual ICollection<SosCompletionConfirmation> CompletionConfirmations { get; set; } =
        new List<SosCompletionConfirmation>();

    public virtual SosShortcut? Shortcut { get; set; }
}
