using SOS.BLL.DTOs.Auth;

namespace SOS.BLL.Validators;

public abstract class PasswordLoginRequestValidator<TRequest> : RequestValidator<TRequest>
    where TRequest : PasswordLoginRequest
{
    protected override void Validate(TRequest request, List<string> errors)
    {
        if (string.IsNullOrWhiteSpace(request.Username)) errors.Add("Username is required.");
        if (string.IsNullOrEmpty(request.Password)) errors.Add("Password is required.");

        if (request.DeviceIdentifier?.Length > 200) errors.Add("DeviceIdentifier is too long.");
        if (request.DeviceName?.Length > 150) errors.Add("DeviceName is too long.");
        if (request.Platform is null || !new[] { "web", "android", "ios" }.Contains(request.Platform.Trim().ToLowerInvariant()))
            errors.Add("Platform must be web, android or ios.");

    }
}
