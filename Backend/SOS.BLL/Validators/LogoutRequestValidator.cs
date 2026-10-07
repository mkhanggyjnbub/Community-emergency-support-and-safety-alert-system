using SOS.BLL.DTOs.Auth;

namespace SOS.BLL.Validators;

public sealed class LogoutRequestValidator : RequestValidator<LogoutRequest>
{
    protected override void Validate(LogoutRequest request, List<string> errors)
    {
        if (string.IsNullOrWhiteSpace(request.Token))
            errors.Add("Token is required.");
    }
}
