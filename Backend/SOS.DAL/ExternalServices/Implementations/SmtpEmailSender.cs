using System.Net;
using System.Diagnostics;
using System.Net.Mail;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SOS.DAL.ExternalServices.Interfaces;
using SOS.DAL.ExternalServices.Options;

namespace SOS.DAL.ExternalServices.Implementations;

public sealed class SmtpEmailSender : IEmailSender
{
    private readonly SmtpOptions _options;
    private readonly ILogger<SmtpEmailSender> _logger;

    public SmtpEmailSender(IOptions<SmtpOptions> options, ILogger<SmtpEmailSender> logger)
    {
        _options = options.Value;
        _logger = logger;
    }

    public async Task SendEmailAsync(string to, string subject, string body, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(_options.Host) || _options.Port is < 1 or > 65535
            || string.IsNullOrWhiteSpace(_options.Username) || string.IsNullOrWhiteSpace(_options.Password))
            throw new InvalidOperationException("SMTP is not configured. Set Smtp:Host, Smtp:Port, Smtp:Username and Smtp:Password.");

        if (_options.SendTimeoutSeconds is < 1 or > 120)
            throw new InvalidOperationException("Smtp:SendTimeoutSeconds must be between 1 and 120.");

        var elapsed = Stopwatch.StartNew();
        using var sendCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        sendCancellation.CancelAfter(TimeSpan.FromSeconds(_options.SendTimeoutSeconds));
        try
        {
            using var client = new SmtpClient(_options.Host, _options.Port)
            {
                Credentials = new NetworkCredential(_options.Username, _options.Password),
                EnableSsl = _options.EnableSsl
            };

            using var mailMessage = new MailMessage
            {
                From = new MailAddress(_options.Username, _options.SenderName),
                Subject = subject,
                Body = body,
                IsBodyHtml = true
            };
            mailMessage.To.Add(to);

            // SmtpClient.Timeout only bounds synchronous Send; async delivery needs cancellation.
            await client.SendMailAsync(mailMessage, sendCancellation.Token);
            _logger.LogInformation("SMTP accepted email after {ElapsedMilliseconds} ms.", elapsed.ElapsedMilliseconds);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (Exception ex) when (sendCancellation.IsCancellationRequested)
        {
            _logger.LogWarning("SMTP delivery timed out after {ElapsedMilliseconds} ms.", elapsed.ElapsedMilliseconds);
            throw new InvalidOperationException("Email delivery timed out.", new TimeoutException("SMTP send deadline exceeded.", ex));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Email delivery failed after {ElapsedMilliseconds} ms.", elapsed.ElapsedMilliseconds);
            // Re-throw so caller knows email failed
            throw new InvalidOperationException("Failed to send email.", ex);
        }
    }
}
