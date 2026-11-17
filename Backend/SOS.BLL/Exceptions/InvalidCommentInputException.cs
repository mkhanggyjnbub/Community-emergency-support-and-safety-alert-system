namespace SOS.BLL.Exceptions;

public sealed class InvalidCommentInputException()
    : ArgumentException("Comment content must contain between 1 and 1000 characters.");
