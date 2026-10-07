using SOS.BLL.DTOs.Auth;

namespace SOS.BLL.Validators;

public sealed class ChangePasswordRequestValidator : RequestValidator<ChangePasswordRequest>
{
    protected override void Validate(ChangePasswordRequest request, List<string> errors)
    {
        var oldPassword = request.OldPassword ?? string.Empty;
        var newPassword = request.NewPassword ?? string.Empty;

        if (oldPassword.Length == 0) errors.Add("Current password is required.");

        if (newPassword.Length == 0) errors.Add("New password is required.");
        else if (!PasswordPolicy.IsStrong(newPassword)) errors.Add(PasswordPolicy.RequirementMessage);
        else if (string.Equals(oldPassword, newPassword, StringComparison.Ordinal))
            errors.Add("The new password must be different from the current password.");

        if (!string.Equals(newPassword, request.ConfirmPassword, StringComparison.Ordinal))
            errors.Add("Password confirmation does not match.");
    }
}
