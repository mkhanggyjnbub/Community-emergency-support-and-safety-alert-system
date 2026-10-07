namespace SOS.BLL.Exceptions;

/// <summary>
/// Raised when a request conflicts with existing state, such as a duplicate email. The API maps it to HTTP 409.
/// </summary>
public sealed class ConflictException(string message) : Exception(message);
