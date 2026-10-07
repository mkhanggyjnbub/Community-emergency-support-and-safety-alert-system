namespace SOS.BLL.Exceptions;

public sealed class InvalidAuthTokenException(string message = "Invalid or expired token.")
    : Exception(message);
