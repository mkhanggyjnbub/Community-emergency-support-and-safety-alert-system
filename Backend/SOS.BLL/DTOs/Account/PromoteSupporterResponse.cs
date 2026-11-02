namespace SOS.BLL.DTOs.Account;
public sealed record PromoteSupporterResponse(Guid UserId, string Code, string Role, string? SupporterStatus, bool Changed);
