using System.Text.RegularExpressions;

namespace SOS.BLL.Validators;

/// <summary>
/// Single source of truth for the account password rule, shared by register, change and reset flows.
/// </summary>
public static partial class PasswordPolicy
{
    public const string RequirementMessage =
        "Password must be at least 8 characters long and contain at least one uppercase letter, one lowercase letter, one number and one special character.";

    public static bool IsStrong(string? password) =>
        !string.IsNullOrEmpty(password) && StrongPattern().IsMatch(password);

    [GeneratedRegex(@"^(?=.*[a-z])(?=.*[A-Z])(?=.*\d)(?=.*[!@#\$%\^&\*\)\(\+=\._-]).{8,}$")]
    private static partial Regex StrongPattern();
}
