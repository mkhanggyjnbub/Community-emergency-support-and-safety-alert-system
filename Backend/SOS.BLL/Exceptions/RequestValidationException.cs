namespace SOS.BLL.Exceptions;

/// <summary>
/// Raised when a request violates input or business-input rules. The API maps it to HTTP 400.
/// </summary>
public sealed class RequestValidationException : Exception
{
    public RequestValidationException(IReadOnlyList<string> errors)
        : base(errors.Count > 0 ? errors[0] : "The request is invalid.")
    {
        Errors = errors;
    }

    public RequestValidationException(string error)
        : this([error])
    {
    }

    public IReadOnlyList<string> Errors { get; }
}
