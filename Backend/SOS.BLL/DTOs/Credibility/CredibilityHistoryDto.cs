using System;

namespace SOS.BLL.DTOs.Credibility;

public sealed record CredibilityHistoryDto(
    Guid HistoryId,
    int PointDelta,
    int BalanceAfter,
    string Reason,
    DateTime CreatedAt,
    string? RestoreRequestStatus = null,
    int? RestoredPoints = null,
    string? RestoreReviewNote = null,
    DateTime? RestoreRequestedAt = null,
    DateTime? RestoreReviewedAt = null,
    Guid? PenaltyAppealId = null
);
