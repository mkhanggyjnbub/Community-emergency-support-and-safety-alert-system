namespace SOS.BLL.Exceptions;

public sealed class RegistrationEmailUnavailableException(Exception innerException)
    : Exception("We couldn't send your verification email. Please try again shortly.", innerException)
{
    public int RetryAfterSeconds => 60;
}
