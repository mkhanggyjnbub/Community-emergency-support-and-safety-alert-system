using System;

namespace SOS.BLL.DTOs.Credibility;

public sealed record CredibilityHistoryDto(
    Guid HistoryId,
    int PointDelta,
    int BalanceAfter,
    string Reason,
    DateTime CreatedAt
);
