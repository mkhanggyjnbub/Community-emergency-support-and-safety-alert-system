using SOS.BLL.DTOs.Auth;

namespace SOS.BLL.Exceptions;

public sealed class DeviceLoginVerificationRequiredException(DeviceLoginVerification verification) : Exception
{
    public DeviceLoginVerification Verification { get; } = verification;
}

public sealed class DeviceLoginEmailUnavailableException(Exception innerException)
    : Exception("The sign-in code could not be emailed. Please try again.", innerException);
