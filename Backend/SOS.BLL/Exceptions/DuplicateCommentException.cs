namespace SOS.BLL.Exceptions;

public sealed class DuplicateCommentException()
    : Exception("You already submitted this comment at this location. Please edit it before trying again.");
