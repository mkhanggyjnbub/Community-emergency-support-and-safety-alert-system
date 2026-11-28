namespace SOS.BLL.Exceptions;

public sealed class EvidenceRecoveryEmailUnavailableException(Exception innerException)
    : Exception("We couldn't send the Evidence PIN recovery email. Please try again shortly.", innerException)
{
    public int RetryAfterSeconds => 60;
}
