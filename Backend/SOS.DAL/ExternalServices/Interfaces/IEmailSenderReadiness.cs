namespace SOS.DAL.ExternalServices.Interfaces;

/// <summary>
/// Exposes configuration readiness without sending a probe email.
/// </summary>
public interface IEmailSenderReadiness
{
    bool IsConfigured { get; }
}
