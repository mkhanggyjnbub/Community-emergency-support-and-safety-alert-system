using System.Text.RegularExpressions;
using SOS.Shared.Contracts.Contacts;

namespace SOS.BLL.Services.Implementations;

internal static partial class ContactSettingValidator
{
    [GeneratedRegex("^\\+[1-9][0-9]{7,14}$")]
    private static partial Regex E164();

    public static IReadOnlyList<ContactSettingItem> Validate(SaveContactSettingsRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.Contacts is null)
            throw new ArgumentException("Contacts are required.");
        if (request.SmsContent is null || request.SmsContent.Length > 2000)
            throw new ArgumentException("SMS content must be at most 2000 characters.");
        if (request.SettingsUpdatedAt == default)
            throw new ArgumentException("A settings revision is required.");

        var result = new List<ContactSettingItem>();
        var phones = new HashSet<string>(StringComparer.Ordinal);
        var ids = new HashSet<Guid>();
        foreach (var item in request.Contacts)
        {
            if (item is null) throw new ArgumentException("Invalid contact.");
            var name = item.ContactName?.Trim();
            if (string.IsNullOrWhiteSpace(name) || name.Length > 150)
                throw new ArgumentException("Contact name must contain 1–150 characters.");
            if (item.ContactId == Guid.Empty ||
                (item.ContactId.HasValue && !ids.Add(item.ContactId.Value)))
                throw new ArgumentException("Duplicate or invalid contact ID.");
            var phone = NormalizePhone(item.PhoneNumber);
            if (!item.ContactId.HasValue && phone is null)
                throw new ArgumentException("A new contact needs a phone number.");
            if ((item.SmsEnabled || item.CallEnabled) && phone is null)
                throw new ArgumentException("SMS and call recipients need a phone number.");
            if (phone is not null && !phones.Add(phone))
                throw new ArgumentException("Duplicate phone number.");
            if (item.CallEnabled ? item.PriorityOrder < 1 : item.PriorityOrder != 0)
                throw new ArgumentException("Invalid call priority.");
            result.Add(new ContactSettingItem
            {
                ContactId = item.ContactId,
                ContactName = name,
                PhoneNumber = phone,
                SmsEnabled = item.SmsEnabled,
                CallEnabled = item.CallEnabled,
                PriorityOrder = item.PriorityOrder
            });
        }
        var priorities = result.Where(item => item.CallEnabled)
            .Select(item => item.PriorityOrder).Order().ToArray();
        if (!priorities.SequenceEqual(Enumerable.Range(1, priorities.Length)))
            throw new ArgumentException("Call priorities must be consecutive and unique.");
        return result;
    }

    private static string? NormalizePhone(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var compact = Regex.Replace(value.Trim(), "[\\s().-]", "");
        if (compact.StartsWith("00", StringComparison.Ordinal)) compact = "+" + compact[2..];
        else if (Regex.IsMatch(compact, "^0[35789][0-9]{8}$")) compact = "+84" + compact[1..];
        else if (Regex.IsMatch(compact, "^84[35789][0-9]{8}$")) compact = "+" + compact;
        if (compact.Length > 20 || !E164().IsMatch(compact))
            throw new ArgumentException("Phone number must be E.164 (or a Vietnamese mobile number).");
        return compact;
    }
}
