using SOS.BLL.DTOs.Account;

namespace SOS.BLL.Services.Interfaces;

public interface IAccountService
{
    Task<IReadOnlyList<AccountResponse>> GetAccountsAsync(
        string accountType,
        string? role,
        string? status,
        string? search,
        bool? ekyc,
        CancellationToken cancellationToken = default);

    IQueryable<AccountResponse> GetAccountsQuery(string accountType);

    Task<AccountDetailResponse?> GetAccountDetailAsync(
        string code,
        string accountType,
        CancellationToken cancellationToken = default);

    Task<bool> UpdateAccountBasicInfoAsync(
        string code,
        string accountType,
        UpdateAccountBasicInfoRequest request,
        CancellationToken cancellationToken = default);

    Task<bool> UpdateAccountStatusAsync(
        string code,
        string accountType,
        UpdateAccountStatusRequest request,
        CancellationToken cancellationToken = default);

    Task<bool> UpdateCredibilityScoreAsync(
        string code,
        UpdateCredibilityScoreRequest request,
        CancellationToken cancellationToken = default);

    Task<AccountDetailResponse> CreateAccountAsync(
        CreateAccountRequest request,
        CancellationToken cancellationToken = default);
}
