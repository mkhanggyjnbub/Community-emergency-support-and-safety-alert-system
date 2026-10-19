using System.Text.RegularExpressions;
using SOS.BLL.DTOs.Auth;

namespace SOS.BLL.Validators;

public sealed partial class VerifyOtpRequestValidator : RequestValidator<VerifyOtpRequest>
{
    protected override void Validate(VerifyOtpRequest request, List<string> errors)
    {
        var email = request.Email?.Trim() ?? string.Empty;
        if (email.Length == 0) errors.Add("Email is required.");
        else if (email.Length > RegisterRequestValidator.EmailMaxLength || !EmailPattern().IsMatch(email))
            errors.Add("Email is not valid.");

        var otp = request.Otp ?? string.Empty;
        if (otp.Length == 0) errors.Add("OTP is required.");
        else if (!OtpPattern().IsMatch(otp)) errors.Add("OTP must be exactly 6 digits.");
    }

    [GeneratedRegex(@"^[^\s@]+@[^\s@]+\.[^\s@]+$")]
    private static partial Regex EmailPattern();

    [GeneratedRegex(@"^\d{6}$")]
    private static partial Regex OtpPattern();
}
