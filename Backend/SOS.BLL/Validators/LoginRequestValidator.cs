using SOS.BLL.DTOs.Auth;
using SOS.Shared.Constants;

namespace SOS.BLL.Validators;

public sealed class LoginRequestValidator : RequestValidator<LoginRequest>
{
    protected override void Validate(LoginRequest request, List<string> errors)
    {
        if (string.IsNullOrWhiteSpace(request.Username)) errors.Add("Username is required.");
        if (string.IsNullOrEmpty(request.Password)) errors.Add("Password is required.");

        var loginType = request.LoginType?.Trim() ?? string.Empty;
        if (!string.Equals(loginType, AuthConstants.UserLoginType, StringComparison.OrdinalIgnoreCase)
            && !string.Equals(loginType, AuthConstants.StaffLoginType, StringComparison.OrdinalIgnoreCase))
        {
            errors.Add("LoginType must be USER or STAFF.");
        }
    }
}
