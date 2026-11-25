namespace SOS.DAL.Entities;

public sealed class SupporterPresence
{
    public Guid PresenceId { get; set; }

    public Guid SupporterUserId { get; set; }

    public string ConnectionId { get; set; } = null!;

    public DateTime ConnectedAt { get; set; }

    public DateTime LastHeartbeatAt { get; set; }

    public DateTime? DisconnectedAt { get; set; }

    public AppUser SupporterUser { get; set; } = null!;
}
