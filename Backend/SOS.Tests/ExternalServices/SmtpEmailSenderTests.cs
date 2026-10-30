using Microsoft.Extensions.Logging.Abstractions;
using System.Net;
using System.Net.Sockets;
using System.Diagnostics;
using Microsoft.Extensions.Options;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SOS.DAL.ExternalServices.Implementations;
using SOS.DAL.ExternalServices.Options;

namespace SOS.Tests.ExternalServices;

[TestClass]
public sealed class SmtpEmailSenderTests
{
    [TestMethod]
    public async Task StalledSmtp_TimesOutWithoutWaitingForClientHttpTimeout()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var sender = CreateLocalSender(port);
        var elapsed = Stopwatch.StartNew();
        var sending = sender.SendEmailAsync("recipient@example.test", "Test", "Test");
        using var connection = await listener.AcceptTcpClientAsync(CancellationToken.None).AsTask().WaitAsync(TimeSpan.FromSeconds(5));
        // Deliberately never send the SMTP greeting, reproducing a stalled server.
        var error = await Assert.ThrowsExactlyAsync<InvalidOperationException>(
            () => sending.WaitAsync(TimeSpan.FromSeconds(5)));
        Assert.IsInstanceOfType<TimeoutException>(error.InnerException);
        Assert.IsTrue(elapsed.Elapsed < TimeSpan.FromSeconds(5));
    }

    [TestMethod]
    public async Task CallerCancellation_RemainsCancellationRatherThanDeliveryFailure()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        using var cancellation = new CancellationTokenSource();
        var sender = CreateLocalSender(((IPEndPoint)listener.LocalEndpoint).Port);
        var sending = sender.SendEmailAsync("recipient@example.test", "Test", "Test", cancellation.Token);
        using var connection = await listener.AcceptTcpClientAsync(CancellationToken.None).AsTask().WaitAsync(TimeSpan.FromSeconds(5));
        cancellation.Cancel();
        await Assert.ThrowsAsync<OperationCanceledException>(() => sending.WaitAsync(TimeSpan.FromSeconds(5)));
    }

    private static SmtpEmailSender CreateLocalSender(int port) => new(Options.Create(new SmtpOptions
    {
        Host = "127.0.0.1", Port = port, Username = "sender@example.test",
        Password = "fake-test-password", SendTimeoutSeconds = 1
    }), NullLogger<SmtpEmailSender>.Instance);

    [TestMethod]
    [DataRow("", "test-password")]
    [DataRow("sender@example.test", "")]
    public async Task MissingCredentials_FailsBeforeConnectingToSmtp(string username, string password)
    {
        var sender = new SmtpEmailSender(Options.Create(new SmtpOptions
        { Host = "smtp.example.test", Port = 587, Username = username, Password = password }),
            NullLogger<SmtpEmailSender>.Instance);
        var error = await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => sender.SendEmailAsync(
            "recipient@example.test", "Test", "Test"));
        StringAssert.Contains(error.Message, "SMTP is not configured.");
        StringAssert.Contains(error.Message, "Smtp:Username");
        Assert.IsFalse(error.Message.Contains("test-password"));
        Assert.IsFalse(error.Message.Contains("sender@example.test"));
    }
}
