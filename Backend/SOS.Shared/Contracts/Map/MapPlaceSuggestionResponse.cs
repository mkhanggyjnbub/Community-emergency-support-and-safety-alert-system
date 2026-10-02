namespace SOS.Shared.Contracts.Map;

public sealed class MapPlaceSuggestionResponse
{
    public required string RefId { get; init; }

    public required string Name { get; init; }

    public required string Address { get; init; }

    public required string Display { get; init; }
}
