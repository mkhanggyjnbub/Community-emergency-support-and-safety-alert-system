using SOS.BLL.DTOs.Auth;
using SOS.Shared.Constants;

namespace SOS.BLL.Validators;

public sealed class LoginRequestValidator : RequestValidator<LoginRequest>
{
    protected override void Validate(LoginRequest request, List<string> errors)
    {
        if (string.IsNullOrWhiteSpace(request.Username)) errors.Add("Username is required.");
        if (string.IsNullOrEmpty(request.Password)) errors.Add("Password is required.");

        if (request.DeviceIdentifier?.Length > 200) errors.Add("DeviceIdentifier is too long.");
        if (request.DeviceName?.Length > 150) errors.Add("DeviceName is too long.");
        if (request.Platform is null || !new[] { "web", "android", "ios" }.Contains(request.Platform.Trim().ToLowerInvariant()))
            errors.Add("Platform must be web, android or ios.");

        var loginType = request.LoginType?.Trim() ?? string.Empty;
        if (!string.Equals(loginType, AuthConstants.UserLoginType, StringComparison.OrdinalIgnoreCase)
            && !string.Equals(loginType, AuthConstants.StaffLoginType, StringComparison.OrdinalIgnoreCase))
        {
            errors.Add("LoginType must be USER or STAFF.");
        }
    }
}
