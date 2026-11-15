namespace SOS.DAL.Entities;

public sealed class CredibilityCheckIn
{
    public Guid CheckInId { get; set; }

    public Guid UserId { get; set; }

    public DateOnly CheckInDate { get; set; }

    public int StreakDays { get; set; }

    public int RewardPoints { get; set; }

    public DateTime CreatedAt { get; set; }

    public AppUser User { get; set; } = null!;
}
