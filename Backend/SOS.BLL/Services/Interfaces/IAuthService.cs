using SOS.Shared.Contracts.Auth;

namespace SOS.BLL.Services.Interfaces;

public interface IAuthService
{
    Task<LoginResponse> LoginAsync(
        LoginRequest request,
        CancellationToken cancellationToken = default);

    Task ChangePasswordAsync(
        Guid userId,
        string loginType,
        ChangePasswordRequest request,
        CancellationToken cancellationToken = default);

    Task<LogoutResponse> LogoutAsync(
        Guid userId,
        string loginType,
        LogoutRequest request,
        CancellationToken cancellationToken = default);

    Task<bool> IsAccessTokenActiveAsync(
        Guid userId,
        string loginType,
        string token,
        CancellationToken cancellationToken = default);

    Task<string> InitiateRegistrationAsync(
        RegisterRequest request,
        CancellationToken cancellationToken = default);

    Task VerifyRegistrationOtpAsync(
        VerifyOtpRequest request,
        CancellationToken cancellationToken = default);
}
