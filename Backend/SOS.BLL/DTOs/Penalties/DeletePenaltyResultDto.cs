namespace SOS.BLL.DTOs.Penalties;

public sealed record DeletePenaltyResultDto(
    Guid PenaltyId,
    string Action,
    string Message);
