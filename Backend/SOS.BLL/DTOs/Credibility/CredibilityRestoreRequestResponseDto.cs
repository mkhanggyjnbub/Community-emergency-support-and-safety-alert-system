using System;

namespace SOS.BLL.DTOs.Credibility;

public sealed record CredibilityRestoreRequestResponseDto(
    Guid RestoreRequestId,
    Guid RequesterUserId,
    Guid CredibilityHistoryId,
    string RequestContent,
    string Status,
    DateTime CreatedAt
);
