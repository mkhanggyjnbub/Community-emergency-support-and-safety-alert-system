namespace SOS.BLL.Exceptions;

public sealed class ForbiddenException(string message) : Exception(message);
