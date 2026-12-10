using SOS.BLL.DTOs.Auth;

namespace SOS.BLL.Services.Interfaces;

public interface IAuthService
{
    Task<LoginResponse> GoogleLoginAsync(GoogleLoginRequest request, CancellationToken cancellationToken = default);
    Task<LoginResponse> LoginAsync(
        LoginRequest request,
        CancellationToken cancellationToken = default);

    Task<LoginResponse> RefreshTokenAsync(
        RefreshTokenRequest request,
        CancellationToken cancellationToken = default);

    Task<PendingDeviceLogin?> GetPendingDeviceLoginAsync(Guid accountId, Guid sessionId, CancellationToken cancellationToken);
    Task DecideDeviceLoginAsync(Guid accountId, Guid sessionId, DeviceLoginDecision decision, CancellationToken cancellationToken);
    Task SendDeviceLoginOtpAsync(DeviceLoginProof proof, CancellationToken cancellationToken);
    Task<LoginResponse?> CompleteDeviceLoginAsync(DeviceLoginProof proof, CancellationToken cancellationToken);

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
