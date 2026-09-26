namespace SOS.Shared.Contracts.SosRequests;

public sealed class CreateSosResponse
{
    public required Guid SosRequestId { get; init; }

    public required Guid ClientRequestId { get; init; }

    public required string Status { get; init; }

    public required DateTimeOffset TriggeredAt { get; init; }

    public required bool Created { get; init; }
}
