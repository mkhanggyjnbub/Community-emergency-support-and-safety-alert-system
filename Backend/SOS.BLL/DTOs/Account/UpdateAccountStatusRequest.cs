namespace SOS.BLL.DTOs.Account;

public record UpdateAccountStatusRequest
{
    public string Status { get; init; } = null!; // pending, active, suspended, deleted
}
