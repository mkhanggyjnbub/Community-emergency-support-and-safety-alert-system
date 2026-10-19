namespace SOS.BLL.Validators;

public interface IRequestValidator<in TRequest>
{
    /// <exception cref="SOS.BLL.Exceptions.RequestValidationException">The request breaks one or more rules.</exception>
    void ValidateAndThrow(TRequest request);
}
