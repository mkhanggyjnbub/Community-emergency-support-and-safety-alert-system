using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SOS.DAL.ExternalServices.Implementations;
using SOS.DAL.ExternalServices.Options;

namespace SOS.Tests.ExternalServices;

[TestClass]
public sealed class SmtpEmailSenderTests
{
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
