namespace SOS.BLL.DTOs.SosRequests;

public sealed class SosMapDetailResponse
{
    public required Guid SosRequestId { get; init; }

    public required string RequesterName { get; init; }

    public string? RequesterPhoneNumber { get; init; }

    public string? RequesterAvatarUrl { get; init; }

    public string? SosImageUrl { get; init; }
}
