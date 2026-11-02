namespace SOS.BLL.DTOs.Profile;

public sealed record CommuneAddressOption(string Code, string Name);

public sealed record ProvinceAddressOption(string Name, IReadOnlyList<string> Wards)
{
    public string Code { get; init; } = string.Empty;
    public IReadOnlyList<CommuneAddressOption> Communes { get; init; } = [];
}
