namespace SOS.BLL.DTOs.Account;

public sealed class AccountListRequest
{
    public string Type { get; set; } = "user";
    public string? Role { get; set; }
    public string? Status { get; set; }
    public string? Search { get; set; }
    public bool? Ekyc { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
}

public sealed record AccountListResponse(IReadOnlyList<AccountResponse> Items, int TotalCount, int Page, int PageSize);
