using System.Text;
using SOS.BLL.DTOs.Profile;

namespace SOS.BLL.Validators;

public sealed class ProfileAddressCatalog
{
    public ProfileAddressCatalog(IEnumerable<ProvinceAddressOption> provinces)
    {
        var source = provinces.ToArray();
        if (source.Any(p => p is null)) throw new InvalidOperationException("Profile address catalog entries cannot be null.");
        var entries = source.Select(p =>
        {
            var communes = (p.Communes ?? []).Select(c => new CommuneAddressOption(
                c.Code?.Trim() ?? string.Empty,
                (c.Name?.Trim() ?? string.Empty).Normalize(NormalizationForm.FormC))).ToArray();
            var wards = communes.Length > 0
                ? communes.Select(c => c.Name).ToArray()
                : (p.Wards ?? []).Select(w => (w?.Trim() ?? string.Empty).Normalize(NormalizationForm.FormC)).ToArray();
            return new ProvinceAddressOption(
                (p.Name?.Trim() ?? string.Empty).Normalize(NormalizationForm.FormC),
                Array.AsReadOnly(wards))
            {
                Code = p.Code?.Trim() ?? string.Empty,
                Communes = Array.AsReadOnly(communes)
            };
        }).ToArray();
        if (entries.Length == 0 || entries.Any(p => p.Name.Length == 0 || p.Wards.Count == 0 || p.Wards.Any(string.IsNullOrWhiteSpace)
            || p.Wards.Distinct(StringComparer.OrdinalIgnoreCase).Count() != p.Wards.Count
            || (p.Communes.Count > 0 && (p.Code.Length != 2 || p.Communes.Any(c => c.Code.Length != 5 || c.Name.Length == 0)
                || p.Communes.Select(c => c.Code).Distinct(StringComparer.Ordinal).Count() != p.Communes.Count)))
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

    public AddressSelection? Resolve(string? provinceCode, string? communeCode)
    {
        if (string.IsNullOrWhiteSpace(provinceCode) || string.IsNullOrWhiteSpace(communeCode)) return null;
        var province = Provinces.FirstOrDefault(p => string.Equals(p.Code, provinceCode.Trim(), StringComparison.Ordinal));
        var commune = province?.Communes.FirstOrDefault(c => string.Equals(c.Code, communeCode.Trim(), StringComparison.Ordinal));
        return commune is null ? null : new AddressSelection(province!.Code, commune.Code, $"{province.Name} - {commune.Name}");
    }

    public AddressSelection? ResolveProvince(string? provinceCode)
    {
        if (string.IsNullOrWhiteSpace(provinceCode)) return null;
        var province = Provinces.FirstOrDefault(p =>
            string.Equals(p.Code, provinceCode.Trim(), StringComparison.Ordinal));
        return province is null
            ? null
            : new AddressSelection(province.Code, null, province.Name);
    }

    public AddressSelection? Resolve(string? canonicalAddress)
    {
        var canonical = Canonicalize(canonicalAddress);
        if (canonical is null) return null;
        foreach (var province in Provinces)
        {
            var prefix = province.Name + " - ";
            if (!canonical.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) continue;
            var communeName = canonical[prefix.Length..];
            var commune = province.Communes.FirstOrDefault(c => string.Equals(c.Name, communeName, StringComparison.OrdinalIgnoreCase));
            return commune is null
                ? new AddressSelection(string.Empty, string.Empty, canonical)
                : new AddressSelection(province.Code, commune.Code, canonical);
        }
        return null;
    }

}

public sealed record AddressSelection(string ProvinceCode, string? CommuneCode, string CanonicalAddress);
