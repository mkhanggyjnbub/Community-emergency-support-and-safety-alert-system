using SOS.BLL.DTOs.Auth;

namespace SOS.BLL.Services.Interfaces;

public interface IAuthService
{
    Task<LoginResponse> GoogleUserLoginAsync(GoogleUserLoginRequest request, CancellationToken cancellationToken = default);
    Task<LoginResponse> GoogleStaffLoginAsync(GoogleStaffLoginRequest request, CancellationToken cancellationToken = default);
    Task<LoginResponse> UserLoginAsync(
        UserLoginRequest request,
        CancellationToken cancellationToken = default);

    Task<LoginResponse> StaffLoginAsync(
        StaffLoginRequest request,
        CancellationToken cancellationToken = default);

    Task<LoginResponse> RefreshTokenAsync(
        RefreshTokenRequest request,
        CancellationToken cancellationToken = default);

    Task ChangePasswordAsync(
        Guid userId,
        string loginType,
        ChangePasswordRequest request,
        CancellationToken cancellationToken = default);

    Task<LogoutResponse> LogoutAsync(
        Guid userId,
        string loginType,
        Guid sessionId,
        CancellationToken cancellationToken = default);

    Task<bool> IsAccessTokenActiveAsync(
        Guid userId,
        string loginType,
        Guid sessionId,
        CancellationToken cancellationToken = default);

    Task<RegistrationChallengeResponse> InitiateRegistrationAsync(
        RegisterRequest request,
        CancellationToken cancellationToken = default);

    Task VerifyRegistrationOtpAsync(
        VerifyOtpRequest request,
        CancellationToken cancellationToken = default);

    Task<RegistrationChallengeResponse> ResendRegistrationOtpAsync(ResendRegistrationOtpRequest request,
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
}
