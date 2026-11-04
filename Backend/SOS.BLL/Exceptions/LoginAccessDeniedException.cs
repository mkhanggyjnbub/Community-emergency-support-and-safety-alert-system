namespace SOS.BLL.Exceptions;
public sealed class LoginAccessDeniedException()
    : Exception("You do not have permission to access this application.");
