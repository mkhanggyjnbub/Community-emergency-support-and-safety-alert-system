using SOS.Shared.Contracts.Auth;

namespace SOS.BLL.Services.Interfaces;

public interface IAuthService
{
    Task<LoginResponse> LoginAsync(
        LoginRequest request,
        CancellationToken cancellationToken = default);

<<<<<<< HEAD
=======
    Task<LoginResponse> RefreshTokenAsync(
        RefreshTokenRequest request,
        CancellationToken cancellationToken = default);

>>>>>>> origin/develop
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
<<<<<<< HEAD
=======

    Task<string> InitiateRegistrationAsync(
        RegisterRequest request,
        CancellationToken cancellationToken = default);

    Task VerifyRegistrationOtpAsync(
        VerifyOtpRequest request,
        CancellationToken cancellationToken = default);

    Task InitiateForgotPasswordAsync(
        ForgotPasswordRequest request,
        CancellationToken cancellationToken = default);

    Task<string> VerifyForgotPasswordOtpAsync(
        VerifyForgotPasswordOtpRequest request,
        CancellationToken cancellationToken = default);

    Task ResetPasswordAsync(
        ResetPasswordRequest request,
        CancellationToken cancellationToken = default);
>>>>>>> origin/develop
}
