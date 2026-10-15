using SOS.BLL.DTOs.Account;

namespace SOS.BLL.Services.Interfaces;

public interface IAccountService
{
    Task<AccountListResponse> GetAccountsAsync(AccountListRequest request, CancellationToken cancellationToken = default);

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
