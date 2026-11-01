using SOS.BLL.Exceptions;

namespace SOS.BLL.Validators;

public abstract class RequestValidator<TRequest> : IRequestValidator<TRequest>
{
    public void ValidateAndThrow(TRequest request)
    {
        var errors = new List<string>();
        if (request is null)
        {
            errors.Add("The request body is required.");
        }
        else
        {
            Validate(request, errors);
        }

        if (errors.Count > 0) throw new RequestValidationException(errors);
    }

    protected abstract void Validate(TRequest request, List<string> errors);
}
