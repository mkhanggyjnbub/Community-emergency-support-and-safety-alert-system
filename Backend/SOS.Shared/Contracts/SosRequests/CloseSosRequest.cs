namespace SOS.Shared.Contracts.SosRequests;

public sealed class CloseSosRequest
{
    public Guid? RequesterUserId { get; init; }

    public DateTimeOffset? ClosedAt { get; init; }
}

public sealed class CloseSosResponse
{
    public required Guid SosRequestId { get; init; }

    public required string Status { get; init; }

    public required DateTimeOffset ClosedAt { get; init; }
}
