namespace SOS.BLL.Exceptions;

public sealed class CommentModerationUnavailableException()
    : Exception("Comment moderation is temporarily unavailable. Please try again.");
