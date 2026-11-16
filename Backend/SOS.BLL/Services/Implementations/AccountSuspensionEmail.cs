using System.Globalization;
using SOS.DAL.Repositories.Models;

namespace SOS.BLL.Services.Implementations;

public static class AccountSuspensionEmail
{
    private static string At(DateTime value) => new DateTimeOffset(DateTime.SpecifyKind(value, DateTimeKind.Utc))
        .ToOffset(TimeSpan.FromHours(7)).ToString("dd MMMM yyyy 'at' HH:mm:ss '(UTC+07:00)'", CultureInfo.InvariantCulture);

    public static string Format(ReportBanEmailData data) =>
        $"Your account was suspended on {At(data.SuspendedAt)}.\n\n" +
        $"Reason: {data.Behavior}\nReview summary: {data.ReviewNote}\n" +
        $"Suspension ends: {(data.Permanent ? "Permanent suspension" : data.SuspendedUntil.HasValue ? At(data.SuspendedUntil.Value) : "Contact support for details")}\n" +
        $"Restriction: Access to protected account features is suspended.\nReference: {data.ReportId}\n\n" +
        "Please contact support if you believe this decision is incorrect.";
}
