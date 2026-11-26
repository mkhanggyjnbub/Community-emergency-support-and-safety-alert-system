using System;
using System.Collections.Generic;

namespace SOS.DAL.Entities;

public partial class ViolationRecord
{
    public Guid ViolationRecordId { get; set; }

    public Guid UserId { get; set; }

    public Guid BehaviorId { get; set; }

    public Guid PenaltyId { get; set; }

    public Guid? SourceReportId { get; set; }

    public Guid? HandledByStaffId { get; set; }

    public string Status { get; set; } = null!;

    public int AppliedCredibilityDeduction { get; set; }

    public int AppliedSupportPointDeduction { get; set; }

    public int AppliedSuspensionMinutes { get; set; }

    public bool AppliedPermanentSuspension { get; set; }

    public string Reason { get; set; } = null!;

    public DateTime CreatedAt { get; set; }

    public DateTime? ResolvedAt { get; set; }

    public const string AppealAnchorPrefix = "appealable:";
    public const string SupporterAppealAnchorPrefix = "appealable:supporter:";
    public const int SupporterSuspensionDays = 7;

    public CredibilityHistory? AppealAnchor => CredibilityHistories.FirstOrDefault(
        row => row.IdempotencyKey?.StartsWith(AppealAnchorPrefix, StringComparison.Ordinal) == true);

    public PointRestoreRequest? Appeal => AppealAnchor?.PointRestoreRequests.SingleOrDefault();

    public const int AppealWindowDays = 7;
    public DateTime? AppealDeadline => AppealAnchor is null ? null : (ResolvedAt ?? CreatedAt).AddDays(AppealWindowDays);
    public DateTime? SupporterSuspensionUntil => AppealAnchor is { } anchor &&
        anchor.IdempotencyKey.StartsWith(SupporterAppealAnchorPrefix, StringComparison.Ordinal)
        ? anchor.CreatedAt.AddDays(SupporterSuspensionDays) : null;

    public DateTime? AccountSuspensionFrom
    {
        get
        {
            if ((!AppliedPermanentSuspension && AppliedSuspensionMinutes <= 0) || AppealDecision == "accepted")
                return null;
            if (AppealSubmittedAt is not { } submittedAt)
                return AppealDeadline;

            var scheduledStart = submittedAt.AddDays(AppealWindowDays);
            return AppealDecision == "rejected" && AppealReviewedAt is { } reviewedAt && reviewedAt < scheduledStart
                ? reviewedAt
                : scheduledStart;
        }
    }

    public string? AppealReason => Appeal?.RequestContent;
    public DateTime? AppealSubmittedAt => Appeal?.CreatedAt;
    public string? AppealDecision => Appeal?.Status switch
    {
        "approved" => "accepted",
        "rejected" => "rejected",
        _ => null
    };
    public string? AppealReviewNote => Appeal?.ReviewNote;
    public DateTime? AppealReviewedAt => Appeal?.ReviewedAt;

    public virtual ViolationBehavior Behavior { get; set; } = null!;

    public virtual ICollection<CredibilityHistory> CredibilityHistories { get; set; } = new List<CredibilityHistory>();

    public virtual Staff? HandledByStaff { get; set; }

    public virtual Penalty Penalty { get; set; } = null!;

    public virtual Report? SourceReport { get; set; }

    public virtual ICollection<SupportPointHistory> SupportPointHistories { get; set; } = new List<SupportPointHistory>();

    public virtual AppUser User { get; set; } = null!;
}
