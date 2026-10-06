using System;
using System.Collections.Generic;

namespace SOS.BLL.DTOs.Credibility;

public sealed record CredibilityHistoryListResponseDto(
    Guid UserId,
    string FullName,
    string Email,
    int TotalItems,
    int PageNumber,
    int PageSize,
    int TotalPages,
    IReadOnlyList<CredibilityHistoryDto> Items
);
