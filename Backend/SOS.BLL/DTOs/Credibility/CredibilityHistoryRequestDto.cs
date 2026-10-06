using System;

namespace SOS.BLL.DTOs.Credibility;

public sealed record CredibilityHistoryRequestDto(
    Guid? TargetUserId = null,
    int PageNumber = 1,
    int PageSize = 10,
    DateTime? FromDate = null,
    DateTime? ToDate = null,
    string? SearchReason = null
);
