using System;
using System.Collections.Generic;
using SOS.BLL.DTOs.SupporterPerformance;

namespace SOS.BLL.DTOs.Credibility;

public sealed record CredibilityResponseDto(
    Guid UserId,
    string FullName,
    string Email,
    string UserType,
    int CredibilityScore,
    string CredibilityStatus,
    IReadOnlyList<CredibilityHistoryDto> RecentHistories,
    int? SupportPoints = null,
    int? TasksDone = null,
    int? TasksResolved = null,
    decimal? AvgResponseSeconds = null,
    string? SupporterStatus = null,
    SupporterLifecycleSummaryDto? SupporterLifecycle = null
);
