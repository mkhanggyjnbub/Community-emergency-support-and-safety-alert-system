namespace SOS.BLL.DTOs.Credibility;

public sealed record CredibilityCheckInDto(
    DateOnly ServerDate,
    bool CheckedInToday,
    int CurrentStreak,
    int DaysUntilReward,
    int NextRewardPoints,
    int RewardPoints,
    int CredibilityScore,
    string CredibilityStatus,
    DateTime? CheckedInAt);
