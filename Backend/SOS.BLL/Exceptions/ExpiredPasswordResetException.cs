namespace SOS.BLL.Exceptions;

public sealed class ExpiredPasswordResetException : Exception
{
    public ExpiredPasswordResetException() : base("Password reset session expired or was already used. Please request a new OTP.") { }
}
