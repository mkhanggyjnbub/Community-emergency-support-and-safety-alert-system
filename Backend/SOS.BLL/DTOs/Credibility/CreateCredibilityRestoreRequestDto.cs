using System;

namespace SOS.BLL.DTOs.Credibility;

public sealed record CreateCredibilityRestoreRequestDto(
    Guid CredibilityHistoryId,
    string RequestContent
);
