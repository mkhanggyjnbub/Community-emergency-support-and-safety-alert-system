namespace SOS.BLL.Exceptions;

public sealed class CommentRateLimitUnavailableException()
    : Exception("Comment creation is temporarily unavailable. Please try again later.");
