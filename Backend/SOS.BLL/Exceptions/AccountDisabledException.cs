namespace SOS.BLL.Exceptions;

public sealed class AccountDisabledException(string message = "This account is disabled.")
    : Exception(message);
