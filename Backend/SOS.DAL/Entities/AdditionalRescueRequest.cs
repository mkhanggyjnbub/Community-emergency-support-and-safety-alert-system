namespace SOS.DAL.Entities;

public sealed class AdditionalRescueRequest
{
    public Guid AdditionalRescueRequestId { get; set; }

    public Guid SosRequestId { get; set; }

    public Guid RequestingRescueRequestId { get; set; }

    public Guid RequestingSupporterUserId { get; set; }

    public string Reason { get; set; } = null!;

    public int RequestedSupporterCount { get; set; }

    public int AcceptedSupporterCount { get; set; }

    public string Status { get; set; } = "active";

    public DateTime CreatedAt { get; set; }

    public DateTime ExpiresAt { get; set; }

    public DateTime? FulfilledAt { get; set; }

    public SosRequest SosRequest { get; set; } = null!;

    public RescueRequest RequestingRescueRequest { get; set; } = null!;

    public AppUser RequestingSupporterUser { get; set; } = null!;

    public ICollection<RescueRequest> AcceptedRescueRequests { get; set; } =
        new List<RescueRequest>();
}
