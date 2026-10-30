using SOS.BLL.DTOs.Auth;

namespace SOS.BLL.Validators;

public abstract class GoogleLoginRequestValidator<TRequest> : RequestValidator<TRequest>
    where TRequest : GoogleLoginRequest
{
    protected override void Validate(TRequest request, List<string> errors)
    {
        if (string.IsNullOrWhiteSpace(request.IdToken) || request.IdToken.Length > 16384)
            errors.Add("Google ID token is required and must not exceed 16384 characters.");
        if (request.DeviceIdentifier?.Length > 200) errors.Add("DeviceIdentifier is too long.");
        if (request.DeviceName?.Length > 150) errors.Add("DeviceName is too long.");
        if (request.Platform is not ("web" or "android" or "ios")) errors.Add("Platform must be web, android or ios.");
        if (request.ExistingPassword?.Length > 256) errors.Add("Password is too long.");
    }
}
