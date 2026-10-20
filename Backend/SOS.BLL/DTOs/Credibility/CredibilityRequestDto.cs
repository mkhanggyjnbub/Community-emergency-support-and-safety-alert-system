using System;

namespace SOS.BLL.DTOs.Credibility;

public sealed record CredibilityRequestDto(Guid? TargetUserId = null);
