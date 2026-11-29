namespace SOS.BLL.Exceptions;

public sealed class InvalidCommentInputException(string? message = null)
    : ArgumentException(message ?? "Comment content must contain between 1 and 1000 characters.");
