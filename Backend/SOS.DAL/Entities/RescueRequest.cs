using System;
using System.Collections.Generic;

namespace SOS.DAL.Entities;

public partial class RescueRequest
{
    public Guid RescueRequestId { get; set; }

    public Guid SosRequestId { get; set; }

    public Guid SupporterUserId { get; set; }

    public Guid? DispatcherStaffId { get; set; }

    public Guid? AdditionalRescueRequestId { get; set; }

    public string Status { get; set; } = null!;

    public DateTime AssignedAt { get; set; }

    public DateTime? RespondedAt { get; set; }

    public DateTime? CompletedAt { get; set; }

    public string? CancelReason { get; set; }

    public DateTime? CancelledAt { get; set; }

    public string? CompletionImageUrl { get; set; }

    public DateTime? CompletionSubmittedAt { get; set; }

    public string? RewardReviewStatus { get; set; }

    public DateTime? ReviewedAt { get; set; }

    public string? ReviewNote { get; set; }

    public virtual Staff? DispatcherStaff { get; set; }

    public virtual AdditionalRescueRequest? AdditionalRescueRequest { get; set; }

    public virtual SosRequest SosRequest { get; set; } = null!;

    public virtual ICollection<SupportPointHistory> SupportPointHistories { get; set; } = new List<SupportPointHistory>();

    public virtual ICollection<SosCompletionConfirmation> InitiatedCompletionConfirmations { get; set; } =
        new List<SosCompletionConfirmation>();

    public virtual AppUser SupporterUser { get; set; } = null!;
}
