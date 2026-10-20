namespace SOS.BLL.Exceptions;

public sealed class AuthenticationFailedException(string message = "Invalid username or password.")
    : Exception(message);
