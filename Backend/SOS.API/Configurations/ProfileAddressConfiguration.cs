using System.Text.Json;
using SOS.BLL.DTOs.Profile;
using SOS.BLL.Validators;

namespace SOS.API.Configurations;

public static class ProfileAddressConfiguration
{
    public static ProfileAddressCatalog Load(string contentRoot)
    {
        using var stream = File.OpenRead(Path.Combine(contentRoot, "Data", "profile-addresses.json"));
        var provinces = JsonSerializer.Deserialize<ProvinceAddressOption[]>(stream,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
            ?? throw new InvalidOperationException("Profile address catalog is invalid.");
        return new ProfileAddressCatalog(provinces);
    }
}
