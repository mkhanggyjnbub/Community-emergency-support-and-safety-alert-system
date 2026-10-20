using SOS.BLL.DTOs.Auth;

namespace SOS.BLL.Validators;

public sealed class ResetPasswordRequestValidator : RequestValidator<ResetPasswordRequest>
{
    protected override void Validate(ResetPasswordRequest request, List<string> errors)
    {
        if (!PasswordPolicy.IsStrong(request.NewPassword ?? string.Empty))
            errors.Add(PasswordPolicy.RequirementMessage);
        if (string.IsNullOrEmpty(request.ConfirmPassword)
            || request.NewPassword != request.ConfirmPassword)
            errors.Add("Password confirmation does not match.");
        if (string.IsNullOrWhiteSpace(request.ResetToken)) errors.Add("Reset token is required.");
    }
}
