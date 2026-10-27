namespace SOS.BLL.DTOs.Credibility;

public sealed record ReviewCredibilityRestoreRequestDto(
    string Decision,
    string ReviewNote,
    int? RestoredPoints = null);
