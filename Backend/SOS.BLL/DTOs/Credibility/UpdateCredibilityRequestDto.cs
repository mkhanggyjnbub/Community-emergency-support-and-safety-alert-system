using System;

namespace SOS.BLL.DTOs.Credibility;

public sealed record UpdateCredibilityRequestDto(
    Guid TargetUserId,
    int PointDelta,
    string Reason,
    Guid? RuleId = null,
    string? IdempotencyKey = null
);
