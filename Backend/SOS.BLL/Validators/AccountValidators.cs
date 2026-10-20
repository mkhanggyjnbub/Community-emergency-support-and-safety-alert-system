using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;
using SOS.BLL.DTOs.Account;
using SOS.BLL.Exceptions;

namespace SOS.BLL.Validators;

internal static class AccountRules
{
    internal static readonly string[] StaffRoles = ["Administrator", "Dispatcher", "MapModerator"];
    internal static readonly string[] UserRoles = ["Customer", "Supporter"];
    internal static readonly string[] Statuses = ["pending", "active", "suspended", "deleted"];
    internal static string Type(string? type) => type?.ToLowerInvariant() is "user" or "staff"
        ? type.ToLowerInvariant() : throw new RequestValidationException("Invalid account type.");
    internal static void Profile(string? name, string? email, string? phone, List<string> errors)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > 150) errors.Add("Full name must contain 1 to 150 characters.");
        if (string.IsNullOrWhiteSpace(email) || email.Trim().Length > 254 || !new EmailAddressAttribute().IsValid(email.Trim())) errors.Add("Email is not valid.");
        if (!string.IsNullOrWhiteSpace(phone) && (phone.Length > 20 || !Regex.IsMatch(phone.Trim(), @"^\+?[0-9][0-9 ]{7,18}[0-9]$"))) errors.Add("Phone number is not valid.");
    }
}

public sealed class AccountListRequestValidator : RequestValidator<AccountListRequest>
{
    protected override void Validate(AccountListRequest request, List<string> errors)
    {
        var type = AccountRules.Type(request.Type);
        if (!string.IsNullOrEmpty(request.Role) && !(type == "user" ? AccountRules.UserRoles : AccountRules.StaffRoles).Contains(request.Role)) errors.Add("Role does not match the account type.");
        if (!string.IsNullOrEmpty(request.Status) && !AccountRules.Statuses.Contains(request.Status)) errors.Add("Invalid status.");
        if (request.Search?.Length > 200) errors.Add("Search must not exceed 200 characters.");
        if (request.Page is < 1 or > 1000000 || request.PageSize is < 1 or > 100) errors.Add("Page must be positive and page size between 1 and 100.");
        if (type == "staff" && request.Ekyc.HasValue) errors.Add("eKYC applies only to users.");
    }
}
public sealed class CreateAccountRequestValidator : RequestValidator<CreateAccountRequest>
{
    protected override void Validate(CreateAccountRequest request, List<string> errors)
    {
        var type = AccountRules.Type(request.AccountType);
        AccountRules.Profile(request.FullName, request.Email, request.PhoneNumber, errors);
        if (string.IsNullOrWhiteSpace(request.PhoneNumber)) errors.Add("Phone number is required.");
        if (!(type == "user" ? AccountRules.UserRoles : AccountRules.StaffRoles).Contains(request.Role)) errors.Add("Role does not match the account type.");
        // Temporary relaxed credentials are explicitly allowed only for admin-provisioned staff.
        if (type == "staff" ? string.IsNullOrEmpty(request.Password) || request.Password.Length < 6 : !PasswordPolicy.IsStrong(request.Password))
            errors.Add(type == "staff" ? "Staff password must contain at least 6 characters." : PasswordPolicy.RequirementMessage);
    }
}
public sealed class UpdateAccountBasicInfoRequestValidator : RequestValidator<UpdateAccountBasicInfoRequest>
{
    protected override void Validate(UpdateAccountBasicInfoRequest request, List<string> errors)
    {
        AccountRules.Profile(request.FullName, request.Email, request.PhoneNumber, errors);
        if (request.Gender?.Length > 20 || request.Address?.Length > 1000) errors.Add("Gender or address exceeds the allowed length.");
        if (request.DateOfBirth > DateOnly.FromDateTime(DateTime.UtcNow)) errors.Add("Date of birth cannot be in the future.");
    }
}
public sealed class UpdateAccountStatusRequestValidator : RequestValidator<UpdateAccountStatusRequest>
{
    protected override void Validate(UpdateAccountStatusRequest request, List<string> errors)
    {
        if (!AccountRules.Statuses.Contains(request.Status?.ToLowerInvariant())) errors.Add("Invalid account status.");
    }
}
public sealed class UpdateCredibilityScoreRequestValidator : RequestValidator<UpdateCredibilityScoreRequest>
{
    protected override void Validate(UpdateCredibilityScoreRequest request, List<string> errors)
    {
        if (request.Score is < 0 or > 100) errors.Add("Credibility score must be between 0 and 100.");
    }
}
