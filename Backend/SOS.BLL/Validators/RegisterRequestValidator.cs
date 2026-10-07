using System.Text.RegularExpressions;
using SOS.BLL.DTOs.Auth;

namespace SOS.BLL.Validators;

public sealed partial class RegisterRequestValidator : RequestValidator<RegisterRequest>
{
    public const int FullNameMaxLength = 150;
    public const int EmailMaxLength = 254;
    public const int PhoneMaxLength = 20;
    public const int PasswordMinLength = 8;

    protected override void Validate(RegisterRequest request, List<string> errors)
    {
        var fullName = request.FullName?.Trim() ?? string.Empty;
        if (fullName.Length == 0) errors.Add("Full name is required.");
        else if (fullName.Length > FullNameMaxLength)
            errors.Add($"Full name must not exceed {FullNameMaxLength} characters.");

        var email = request.Email?.Trim() ?? string.Empty;
        if (email.Length == 0) errors.Add("Email is required.");
        else if (email.Length > EmailMaxLength || !EmailPattern().IsMatch(email))
            errors.Add("Email is not valid.");

        var phone = request.Phone?.Trim() ?? string.Empty;
        if (phone.Length == 0) errors.Add("Phone number is required.");
        else if (phone.Length > PhoneMaxLength || !PhonePattern().IsMatch(phone))
            errors.Add("Phone number is not valid.");

        var password = request.Password ?? string.Empty;
        if (password.Length == 0) errors.Add("Password is required.");
        else if (!PasswordPattern().IsMatch(password))
            errors.Add(
                "Password must be at least 8 characters long and contain at least one uppercase letter, one lowercase letter, one number and one special character.");
    }

    [GeneratedRegex(@"^[^\s@]+@[^\s@]+\.[^\s@]+$")]
    private static partial Regex EmailPattern();

    [GeneratedRegex(@"^\+?[0-9][0-9 ]{7,18}[0-9]$")]
    private static partial Regex PhonePattern();

    [GeneratedRegex(@"^(?=.*[a-z])(?=.*[A-Z])(?=.*\d)(?=.*[!@#\$%\^&\*\)\(\+=\._-]).{8,}$")]
    private static partial Regex PasswordPattern();
}
