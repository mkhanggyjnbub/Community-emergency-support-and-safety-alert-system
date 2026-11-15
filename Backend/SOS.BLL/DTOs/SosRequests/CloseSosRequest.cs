namespace SOS.BLL.DTOs.SosRequests;

public sealed class CloseSosRequest
{
    public DateTimeOffset? ClosedAt { get; init; }

    public string ReasonCode { get; init; } = string.Empty;

    public string? ReasonDetail { get; init; }
}

public sealed class CloseSosResponse
{
    public required Guid SosRequestId { get; init; }

    public required string Status { get; init; }

    public required DateTimeOffset ClosedAt { get; init; }

    public required string ReasonCode { get; init; }

    public string? ReasonDetail { get; init; }
}
