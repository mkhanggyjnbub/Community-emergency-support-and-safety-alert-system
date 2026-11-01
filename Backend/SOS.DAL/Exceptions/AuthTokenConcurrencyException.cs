namespace SOS.DAL.Exceptions;

public sealed class AuthTokenConcurrencyException(Exception innerException)
    : Exception("The token has already been consumed or revoked.", innerException);
