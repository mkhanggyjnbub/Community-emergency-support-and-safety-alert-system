namespace SOS.BLL.Exceptions;

public sealed class PasswordResetEmailUnavailableException(Exception? innerException = null)
    : Exception("We couldn't send the password reset email. Please try again shortly.", innerException)
{
    public int RetryAfterSeconds => 60;
}
