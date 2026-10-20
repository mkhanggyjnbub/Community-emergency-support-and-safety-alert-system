using System;
using System.Collections.Generic;

namespace SOS.BLL.DTOs.Credibility;

public sealed record CredibilityResponseDto(
    Guid UserId,
    string FullName,
    string Email,
    string UserType,
    int CredibilityScore,
    string CredibilityStatus,
    IReadOnlyList<CredibilityHistoryDto> RecentHistories
);
