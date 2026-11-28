namespace SOS.BLL.DTOs.Violations;

public sealed record ApplyViolationRequestDto(
    Guid UserId,
    Guid PenaltyId,
    string Reason,
    Guid? SourceReportId = null,
    string? IdempotencyKey = null);
