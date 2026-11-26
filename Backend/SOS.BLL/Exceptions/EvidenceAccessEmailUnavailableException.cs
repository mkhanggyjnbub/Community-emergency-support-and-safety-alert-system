namespace SOS.BLL.Exceptions;

public sealed class EvidenceAccessEmailUnavailableException(Exception innerException)
    : Exception("The Evidence access approval code could not be delivered. Please try again.", innerException);
