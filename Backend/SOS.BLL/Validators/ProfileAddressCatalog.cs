using System.Text;
using SOS.BLL.DTOs.Profile;

namespace SOS.BLL.Validators;

public sealed class ProfileAddressCatalog
{
    public ProfileAddressCatalog(IEnumerable<ProvinceAddressOption> provinces)
    {
        var source = provinces.ToArray();
        if (source.Any(p => p is null)) throw new InvalidOperationException("Profile address catalog entries cannot be null.");
        var entries = source.Select(p => new ProvinceAddressOption((p.Name?.Trim() ?? "").Normalize(NormalizationForm.FormC),
            Array.AsReadOnly((p.Wards ?? []).Select(w => (w?.Trim() ?? "").Normalize(NormalizationForm.FormC)).ToArray()))).ToArray();
        if (entries.Length == 0 || entries.Any(p => p.Name.Length == 0 || p.Wards.Count == 0 || p.Wards.Any(string.IsNullOrWhiteSpace)
            || p.Wards.Distinct(StringComparer.OrdinalIgnoreCase).Count() != p.Wards.Count)
            || entries.Select(p => p.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count() != entries.Length)
            throw new InvalidOperationException("The profile address catalog must contain unique provinces and non-empty, unique wards.");
        Provinces = Array.AsReadOnly(entries);
    }

    public IReadOnlyList<ProvinceAddressOption> Provinces { get; }

    public string? Canonicalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var text = value.Trim().Normalize(NormalizationForm.FormC);
        var separator = text.IndexOf(" - ", StringComparison.Ordinal);
        if (separator < 1) return null;
        var province = Provinces.FirstOrDefault(p => string.Equals(p.Name, text[..separator].Trim(), StringComparison.OrdinalIgnoreCase));
        var ward = province?.Wards.FirstOrDefault(w => string.Equals(w, text[(separator + 3)..].Trim(), StringComparison.OrdinalIgnoreCase));
        return ward is null ? null : $"{province!.Name} - {ward}";
    }

}
